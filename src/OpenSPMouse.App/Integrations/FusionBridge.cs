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
    private readonly TcpListener _listener = new(IPAddress.Loopback, Port);
    private readonly CancellationTokenSource _stop = new();
    private readonly Channel<string> _commands = Channel.CreateBounded<string>(new BoundedChannelOptions(32)
    {
        SingleReader = true,
        FullMode = BoundedChannelFullMode.DropOldest
    });
    private readonly object _gate = new();
    private MotionFrame _motion = MotionFrame.Zero;
    private Task? _acceptLoop;
    private bool _connected;
    private string _context = "fusion.design";

    public event Action? ConnectionChanged;
    public event Action<string>? ContextChanged;
    public bool IsConnected => Volatile.Read(ref _connected);
    public string Context => Volatile.Read(ref _context);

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

    public bool SendCommand(string command)
    {
        if (!IsConnected) return false;
        return TryBuildCommandMessage(command, out var message) && _commands.Writer.TryWrite(message);
    }

    internal static bool TryBuildCommandMessage(string command, out string message)
    {
        message = string.Empty;
        if (string.IsNullOrWhiteSpace(command)) return false;
        var name = command.Trim().ToLowerInvariant();
        if (name.StartsWith("tool:", StringComparison.Ordinal))
        {
            var slug = name[5..];
            if (slug.Length is < 1 or > 64 || slug.Any(ch =>
                    !(char.IsAsciiLetterLower(ch) || char.IsAsciiDigit(ch) || ch == '-')))
                return false;
            message = JsonSerializer.Serialize(new { t = "tool", name = slug });
            return true;
        }
        if (name.StartsWith("view:", StringComparison.Ordinal)) name = name[5..];
        if (name.StartsWith("view.", StringComparison.Ordinal)) name = name[5..];
        if (name is not ("front" or "back" or "left" or "right" or "top" or "bottom" or "iso" or "fit" or "home" or
            "roll90" or "roll90-ccw"))
            return false;
        message = JsonSerializer.Serialize(new { t = "view", name });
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
        Volatile.Write(ref _connected, true);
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
            Volatile.Write(ref _connected, false);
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
            if (TryReadContext(line, out var context)) SetContext(context);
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
        if (_acceptLoop is not null)
        {
            try { await _acceptLoop.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        _stop.Dispose();
    }
}
