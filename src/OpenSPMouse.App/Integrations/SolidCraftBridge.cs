using System.Buffers;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using OpenSPMouse.Core;

namespace OpenSPMouse.App.Integrations;

/// <summary>Server for SolidCraft's documented local device-app navigation bridge.</summary>
internal sealed class SolidCraftBridge : IAsyncDisposable
{
    private readonly TcpListener _listener;
    private readonly CancellationTokenSource _stop = new();
    private readonly object _gate = new();
    // Commands belong to one TCP session. A shared queue could replay a previous
    // client's buttons/views after reconnect, and DropOldest could lose button-up.
    private Channel<string>? _sessionCommands;
    private MotionFrame _motion = MotionFrame.Zero;
    private Task? _acceptLoop;
    private bool _connected;

    public event Action? ConnectionChanged;
    public bool IsConnected => Volatile.Read(ref _connected);
    internal int BoundPort => ((IPEndPoint)_listener.LocalEndpoint).Port;

    public SolidCraftBridge(int port = 8765)
    {
        _listener = new TcpListener(IPAddress.Loopback, port);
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

    public void ForwardButton(ButtonEvent button)
    {
        if (button.Key is < 1 or > 255) return;
        lock (_gate)
            _sessionCommands?.Writer.TryWrite(JsonSerializer.Serialize(new
            {
                t = "button", key = button.Key, down = button.Down
            }));
    }

    public bool SendView(string view)
    {
        var name = view.Trim().ToLowerInvariant();
        if (name.StartsWith("view:", StringComparison.Ordinal)) name = name[5..];
        if (name.StartsWith("view.", StringComparison.Ordinal)) name = name[5..];
        if (name is not ("front" or "back" or "left" or "right" or "top" or "bottom" or "iso" or "fit"))
            return false;
        lock (_gate)
            return _sessionCommands?.Writer.TryWrite(JsonSerializer.Serialize(new { t = "view", name })) == true;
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
            catch (Exception ex) when (ex is IOException or SocketException or OperationCanceledException or TimeoutException or ObjectDisposedException or InvalidDataException or DecoderFallbackException) { }
            finally { client.Dispose(); }
        }
    }

    private async Task HandleClientAsync(TcpClient client, CancellationToken token)
    {
        client.NoDelay = true;
        await using var stream = client.GetStream();
        var reader = new BoundedLineReader(stream);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };

        // SolidCraft speaks first; refuse unrelated local clients.
        using var helloTimeout = CancellationTokenSource.CreateLinkedTokenSource(token);
        helloTimeout.CancelAfter(TimeSpan.FromSeconds(3));
        var hello = await reader.ReadLineAsync(helloTimeout.Token).ConfigureAwait(false);
        if (hello is null || !IsSolidCraftHello(hello)) return;
        await writer.WriteLineAsync(JsonSerializer.Serialize(new
        {
            t = "hello", server = "OpenSPMouse", device = "3Dconnexion SpacePilot Pro"
        })).ConfigureAwait(false);
        var commands = Channel.CreateUnbounded<string>(new UnboundedChannelOptions
        {
            SingleReader = true,
            SingleWriter = false
        });
        lock (_gate)
        {
            _sessionCommands = commands;
            Volatile.Write(ref _connected, true);
        }
        try
        {
            ConnectionChanged?.Invoke();
            using var sessionStop = CancellationTokenSource.CreateLinkedTokenSource(token);
            var output = WriteLoopAsync(writer, commands.Reader, sessionStop.Token);
            var input = DrainInputAsync(reader, sessionStop.Token);
            await Task.WhenAny(output, input).ConfigureAwait(false);
            sessionStop.Cancel();
            // Closing the socket also unblocks an in-progress write when the peer
            // disconnects without reading its queued commands.
            client.Close();
            try { await Task.WhenAll(output, input).ConfigureAwait(false); }
            catch (Exception ex) when (ex is OperationCanceledException or IOException or SocketException or ObjectDisposedException) { }
        }
        finally
        {
            lock (_gate)
            {
                if (ReferenceEquals(_sessionCommands, commands))
                {
                    _sessionCommands = null;
                    _motion = MotionFrame.Zero;
                    Volatile.Write(ref _connected, false);
                }
                commands.Writer.TryComplete();
            }
            ConnectionChanged?.Invoke();
        }
    }

    private static bool IsSolidCraftHello(string line)
    {
        try
        {
            using var json = JsonDocument.Parse(line);
            var root = json.RootElement;
            return root.ValueKind == JsonValueKind.Object
                && root.TryGetProperty("t", out var type)
                && type.ValueKind == JsonValueKind.String
                && type.GetString() == "hello"
                && root.TryGetProperty("app", out var app)
                && app.ValueKind == JsonValueKind.String
                && app.GetString() == "solidcraft";
        }
        catch (JsonException) { return false; }
    }

    private async Task WriteLoopAsync(StreamWriter writer, ChannelReader<string> commands, CancellationToken token)
    {
        var last = MotionFrame.Zero;
        // SolidCraft switches from its direct HID reader to this device app on
        // the first motion or button packet. Claim ownership immediately, even
        // while the cap rests, so its native reader cannot race our HID input.
        await writer.WriteLineAsync(JsonSerializer.Serialize(new
        {
            t = "motion", tx = 0, ty = 0, tz = 0, rx = 0, ry = 0, rz = 0
        })).ConfigureAwait(false);
        while (!token.IsCancellationRequested)
        {
            // Leave room for the motion frame even during a burst of button/view commands.
            for (var i = 0; i < 64 && commands.TryRead(out var command); i++)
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
            await Task.Delay(20, token).ConfigureAwait(false);
        }
    }

    private static async Task DrainInputAsync(BoundedLineReader reader, CancellationToken token)
    {
        while (await reader.ReadLineAsync(token).ConfigureAwait(false) is not null) { }
    }

    /// <summary>
    /// Limits each loopback line while reading bytes, before allocating or
    /// decoding the full message. It keeps bytes after a newline for the next
    /// read, including when SolidCraft sends multiple lines in one TCP packet.
    /// </summary>
    private sealed class BoundedLineReader(Stream stream)
    {
        private const int MaximumLineBytes = 4096;
        private static readonly UTF8Encoding StrictUtf8 = new(false, true);
        private readonly byte[] _buffer = new byte[1024];
        private int _start;
        private int _end;
        private bool _firstLine = true;

        internal async Task<string?> ReadLineAsync(CancellationToken token)
        {
            var line = new ArrayBufferWriter<byte>(256);
            while (true)
            {
                if (_start == _end)
                {
                    _start = 0;
                    _end = await stream.ReadAsync(_buffer, token).ConfigureAwait(false);
                    if (_end == 0)
                        return line.WrittenCount == 0 ? null : Decode(line.WrittenSpan);
                }
                var pending = _buffer.AsSpan(_start, _end - _start);
                var newline = pending.IndexOf((byte)'\n');
                var count = newline < 0 ? pending.Length : newline;
                if (line.WrittenCount + count > MaximumLineBytes)
                    throw new InvalidDataException("SolidCraft bridge line exceeds 4096 bytes.");
                line.Write(pending[..count]);
                _start += count;
                if (newline < 0) continue;
                _start++;
                return Decode(line.WrittenSpan);
            }
        }

        private string Decode(ReadOnlySpan<byte> line)
        {
            if (line.Length > 0 && line[^1] == '\r') line = line[..^1];
            // StreamReader previously consumed an optional UTF-8 BOM on the
            // first message. Keep that valid handshake behavior.
            if (_firstLine)
            {
                _firstLine = false;
                if (line.Length >= 3 && line[0] == 0xEF &&
                    line[1] == 0xBB && line[2] == 0xBF) line = line[3..];
            }
            return StrictUtf8.GetString(line);
        }
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        _listener.Stop();
        lock (_gate) _sessionCommands?.Writer.TryComplete();
        if (_acceptLoop is not null)
        {
            try { await _acceptLoop.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        _stop.Dispose();
    }
}
