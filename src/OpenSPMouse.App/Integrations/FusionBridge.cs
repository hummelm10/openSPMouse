using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using OpenSPMouse.Core;

namespace OpenSPMouse.App.Integrations;

/// <summary>Loopback-only motion stream for the separately tracked Fusion add-in.</summary>
internal sealed class FusionBridge : IAsyncDisposable
{
    public const int Port = 39030;
    private readonly TcpListener _listener;
    private readonly TimeSpan _commandTimeout;
    private readonly CancellationTokenSource _stop = new();
    private readonly Channel<string> _commands = Channel.CreateBounded<string>(new BoundedChannelOptions(32)
    {
        SingleReader = false,
        FullMode = BoundedChannelFullMode.Wait
    });
    private readonly object _gate = new();
    private readonly object _commandGate = new();
    private readonly Dictionary<long, TaskCompletionSource<AppCommandOutcome>> _pendingCommands = [];
    private MotionFrame _motion = MotionFrame.Zero;
    private Task? _acceptLoop;
    private bool _connected;
    private string _context = "fusion.design";
    private long _nextCommandId;

    public event Action? ConnectionChanged;
    public event Action<string>? ContextChanged;
    public bool IsConnected => Volatile.Read(ref _connected);
    public string Context => Volatile.Read(ref _context);
    internal int ListeningPort => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public FusionBridge() : this(Port) { }

    internal FusionBridge(int port, TimeSpan? commandTimeout = null)
    {
        _listener = new TcpListener(IPAddress.Loopback, port);
        _commandTimeout = commandTimeout ?? TimeSpan.FromSeconds(5);
        if (_commandTimeout <= TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(commandTimeout));
    }

    public Task StartAsync(CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        _listener.Start(1);
        _acceptLoop = AcceptLoopAsync(_stop.Token);
        return Task.CompletedTask;
    }

    public void UpdateMotion(MotionFrame frame)
    {
        lock (_gate) _motion = frame;
    }

    public async Task<AppCommandOutcome> SendCommandAsync(string command, CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();
        var id = Interlocked.Increment(ref _nextCommandId);
        if (!TryBuildCommandMessage(command, id, out var message)) return AppCommandOutcome.Unavailable;
        var pending = new TaskCompletionSource<AppCommandOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        lock (_commandGate)
        {
            if (!IsConnected) return AppCommandOutcome.Unavailable;
            _pendingCommands.Add(id, pending);
            if (!_commands.Writer.TryWrite(message))
            {
                _pendingCommands.Remove(id);
                return AppCommandOutcome.Unconfirmed;
            }
        }
        try
        {
            return await pending.Task.WaitAsync(_commandTimeout, cancellationToken).ConfigureAwait(false);
        }
        catch (TimeoutException) { return AppCommandOutcome.Unconfirmed; }
        finally
        {
            lock (_commandGate) _pendingCommands.Remove(id);
        }
    }

    internal static bool TryBuildCommandMessage(string command, out string message) =>
        TryBuildCommandMessage(command, null, out message);

    internal static bool TryBuildCommandMessage(string command, long? id, out string message)
    {
        message = string.Empty;
        if (id is <= 0) return false;
        if (string.IsNullOrWhiteSpace(command)) return false;
        var name = command.Trim().ToLowerInvariant();
        if (name.StartsWith("tool:", StringComparison.Ordinal))
        {
            var slug = name[5..];
            if (slug.Length is < 1 or > 64 || slug.Any(ch =>
                    !(char.IsAsciiLetterLower(ch) || char.IsAsciiDigit(ch) || ch == '-')))
                return false;
            message = id is long commandId
                ? JsonSerializer.Serialize(new { t = "tool", name = slug, id = commandId })
                : JsonSerializer.Serialize(new { t = "tool", name = slug });
            return true;
        }
        if (name.StartsWith("view:", StringComparison.Ordinal)) name = name[5..];
        if (name.StartsWith("view.", StringComparison.Ordinal)) name = name[5..];
        if (name is not ("front" or "back" or "left" or "right" or "top" or "bottom" or "iso" or "fit" or "home" or
            "roll90" or "roll90-ccw"))
            return false;
        message = id is long viewCommandId
            ? JsonSerializer.Serialize(new { t = "view", name, id = viewCommandId })
            : JsonSerializer.Serialize(new { t = "view", name });
        return true;
    }

    private async Task AcceptLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            TcpClient client;
            try { client = await _listener.AcceptTcpClientAsync(token).ConfigureAwait(false); }
            catch (OperationCanceledException) { break; }
            catch (ObjectDisposedException) { break; }
            try { await HandleClientAsync(client, token).ConfigureAwait(false); }
            catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or TimeoutException or ObjectDisposedException) { }
            finally { client.Dispose(); }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken token)
    {
        client.NoDelay = true;
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, new UTF8Encoding(false), leaveOpen: true);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
        var line = await reader.ReadLineAsync(token).AsTask().WaitAsync(TimeSpan.FromSeconds(3), token).ConfigureAwait(false);
        if (line is null || !IsFusionHello(line)) return;
        await writer.WriteLineAsync(JsonSerializer.Serialize(new { t = "hello", server = "OpenSPMouse", version = 1 })).ConfigureAwait(false);
        SetContext("fusion.design");
        lock (_commandGate) Volatile.Write(ref _connected, true);
        ConnectionChanged?.Invoke();

        using var sessionStop = CancellationTokenSource.CreateLinkedTokenSource(token);
        var output = WriteLoopAsync(writer, sessionStop.Token);
        var input = DrainInputAsync(reader, sessionStop.Token);
        await Task.WhenAny(output, input).ConfigureAwait(false);
        sessionStop.Cancel();
        try { await Task.WhenAll(output, input).ConfigureAwait(false); }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or SocketException or ObjectDisposedException) { }
        finally
        {
            EndSession();
            SetContext("fusion.design");
            ConnectionChanged?.Invoke();
        }
    }

    internal static bool IsFusionHello(string line)
    {
        if (line.Length > 4096) return false;
        try
        {
            using var json = JsonDocument.Parse(line);
            var root = json.RootElement;
            return root.ValueKind == JsonValueKind.Object &&
                root.TryGetProperty("t", out var type) && type.ValueKind == JsonValueKind.String &&
                type.GetString() == "hello" &&
                root.TryGetProperty("app", out var app) && app.ValueKind == JsonValueKind.String &&
                app.GetString() == "openspmouse-fusion";
        }
        catch (JsonException) { return false; }
    }

    private async Task WriteLoopAsync(StreamWriter writer, CancellationToken token)
    {
        var last = MotionFrame.Zero;
        while (!token.IsCancellationRequested)
        {
            while (_commands.Reader.TryRead(out var command))
                await writer.WriteLineAsync(command).ConfigureAwait(false);
            MotionFrame current;
            lock (_gate) current = _motion;
            if (!current.IsZero || !last.IsZero)
            {
                var message = current.IsZero
                    ? JsonSerializer.Serialize(new { t = "rest" })
                    : JsonSerializer.Serialize(new { t = "motion", tx = current.Tx, ty = current.Ty,
                        tz = current.Tz, rx = current.Rx, ry = current.Ry, rz = current.Rz });
                await writer.WriteLineAsync(message).ConfigureAwait(false);
                last = current;
            }
            await Task.Delay(33, token).ConfigureAwait(false);
        }
    }

    private async Task DrainInputAsync(StreamReader reader, CancellationToken token)
    {
        string? line;
        while ((line = await reader.ReadLineAsync(token).ConfigureAwait(false)) is not null)
        {
            if (TryReadContext(line, out var context)) SetContext(context);
            else if (TryReadCommandResult(line, out var id, out var outcome))
            {
                lock (_commandGate)
                {
                    if (_pendingCommands.Remove(id, out var pending))
                        pending.TrySetResult(outcome);
                }
            }
        }
    }

    internal static bool TryReadCommandResult(string line, out long id, out AppCommandOutcome outcome)
    {
        id = 0;
        outcome = AppCommandOutcome.Unconfirmed;
        if (line.Length > 4096) return false;
        try
        {
            using var json = JsonDocument.Parse(line);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("t", out var type) || type.ValueKind != JsonValueKind.String ||
                type.GetString() != "command_result" ||
                !root.TryGetProperty("id", out var commandId) || commandId.ValueKind != JsonValueKind.Number ||
                !commandId.TryGetInt64(out id) || id <= 0 ||
                !root.TryGetProperty("ok", out var ok) || ok.ValueKind is not (JsonValueKind.True or JsonValueKind.False) ||
                !root.TryGetProperty("reason", out var reason) || reason.ValueKind != JsonValueKind.String)
                return false;
            var accepted = ok.GetBoolean();
            outcome = (accepted, reason.GetString()) switch
            {
                (true, "started") => AppCommandOutcome.Accepted,
                (false, "unavailable") => AppCommandOutcome.Unavailable,
                (false, "error") => AppCommandOutcome.Failed,
                _ => AppCommandOutcome.Unconfirmed
            };
            return outcome != AppCommandOutcome.Unconfirmed;
        }
        catch (JsonException) { return false; }
    }

    private void EndSession()
    {
        lock (_commandGate)
        {
            Volatile.Write(ref _connected, false);
            while (_commands.Reader.TryRead(out _)) { }
            foreach (var pending in _pendingCommands.Values)
                pending.TrySetResult(AppCommandOutcome.Unconfirmed);
            _pendingCommands.Clear();
        }
    }

    internal static bool TryReadContext(string line, out string context)
    {
        context = string.Empty;
        if (line.Length > 4096) return false;
        try
        {
            using var json = JsonDocument.Parse(line);
            var root = json.RootElement;
            if (root.ValueKind != JsonValueKind.Object ||
                !root.TryGetProperty("t", out var type) || type.ValueKind != JsonValueKind.String ||
                type.GetString() != "context" ||
                !root.TryGetProperty("value", out var value) || value.ValueKind != JsonValueKind.String)
                return false;
            var reported = value.GetString();
            if (reported is null ||
                (reported is not ("fusion.design" or "fusion.sketch") && !IsValidTabContext(reported)))
                return false;
            context = reported;
            return true;
        }
        catch (JsonException) { return false; }
    }

    private static bool IsValidTabContext(string? value)
    {
        const string prefix = "fusion.tab.";
        if (value is null || !value.StartsWith(prefix, StringComparison.Ordinal)) return false;
        var id = value.AsSpan(prefix.Length);
        if (id.Length is < 1 or > 64) return false;
        foreach (var ch in id)
            if (!(char.IsAsciiLetterLower(ch) || char.IsAsciiDigit(ch) || ch is '-' or '_'))
                return false;
        return true;
    }

    private void SetContext(string context)
    {
        if (string.Equals(Context, context, StringComparison.Ordinal)) return;
        Volatile.Write(ref _context, context);
        ContextChanged?.Invoke(context);
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        _listener.Stop();
        _commands.Writer.TryComplete();
        EndSession();
        if (_acceptLoop is not null)
        {
            try { await _acceptLoop.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        _stop.Dispose();
    }
}
