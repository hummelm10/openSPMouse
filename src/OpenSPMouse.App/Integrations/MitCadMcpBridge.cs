using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using OpenSPMouse.Core;

namespace OpenSPMouse.App.Integrations;

/// <summary>Persistent MCP stdio client for MitCad's documented live ui_navigate tool.</summary>
internal sealed class MitCadMcpBridge : IAsyncDisposable
{
    private readonly Func<IMitCadMcpTransport> _createTransport;
    private readonly TimeSpan _reconnectDelay;
    private readonly TimeSpan _requestTimeout;
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonElement>> _pending = new();
    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private readonly SemaphoreSlim _commandGate = new(1, 1);
    private readonly object _motionGate = new();
    private MotionFrame _motion = MotionFrame.Zero;
    private MotionFrame _lastSent = MotionFrame.Zero;
    private Task? _loop;
    private Task? _contextLoop;
    private Task? _readLoop;
    private IMitCadMcpTransport? _transport;
    private long _nextId;
    private volatile bool _active;
    private volatile bool _connected;
    private volatile bool _supportsState;
    private string _context = string.Empty;
    private string _status = "MitCad MCP: waiting for the application; turn off MitCad's physical 3D mouse input";

    public event Action? ConnectionChanged;
    public event Action<string>? ContextChanged;
    public string Status => Volatile.Read(ref _status);
    public string Context => Volatile.Read(ref _context);

    public MitCadMcpBridge() : this(StartProcessTransport,
        TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(3)) { }

    internal MitCadMcpBridge(Func<IMitCadMcpTransport> createTransport,
        TimeSpan reconnectDelay, TimeSpan requestTimeout)
    {
        _createTransport = createTransport ?? throw new ArgumentNullException(nameof(createTransport));
        if (reconnectDelay <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(reconnectDelay));
        if (requestTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(requestTimeout));
        _reconnectDelay = reconnectDelay;
        _requestTimeout = requestTimeout;
    }

    public void SetActive(bool active)
    {
        _active = active;
        if (!active)
        {
            UpdateMotion(MotionFrame.Zero);
            return;
        }
        _loop ??= Task.Run(() => MotionLoopAsync(_stop.Token));
        _contextLoop ??= Task.Run(() => ContextLoopAsync(_stop.Token));
    }

    public void UpdateMotion(MotionFrame frame)
    {
        lock (_motionGate) _motion = frame;
    }

    public async Task<bool> ExecuteCommandAsync(string command, CancellationToken cancellationToken)
    {
        if (!_connected || string.IsNullOrWhiteSpace(command)) return false;
        var id = command.Trim();
        try
        {
            await _commandGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                if (id is "view:roll90" or "view.roll90" or "roll90")
                    return await RollCameraAsync(clockwise: true, cancellationToken)
                        .ConfigureAwait(false);
                if (id is "view:roll90-ccw" or "view.roll90-ccw" or "roll90-ccw")
                    return await RollCameraAsync(clockwise: false, cancellationToken)
                        .ConfigureAwait(false);
                if (id.StartsWith("view:", StringComparison.OrdinalIgnoreCase))
                    id = "view." + id[5..];
                if (id is "front" or "back" or "left" or "right" or "top" or
                    "bottom" or "iso" or "fit" or "home")
                    id = "view." + id;
                await CallToolAsync("ui_command", new { id }, cancellationToken)
                    .ConfigureAwait(false);
                return true;
            }
            finally { _commandGate.Release(); }
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or
            OperationCanceledException or TimeoutException or JsonException or KeyNotFoundException)
        {
            SetStatus("MitCad command failed: " + ex.Message);
            return false;
        }
    }

    private async Task<bool> RollCameraAsync(bool clockwise, CancellationToken token)
    {
        var result = await CallToolAsync("ui_camera", new { }, token).ConfigureAwait(false);
        var camera = result.GetProperty("structuredContent").GetProperty("camera");
        var eye = ReadVector(camera, "eye");
        var target = ReadVector(camera, "target");
        var up = ReadVector(camera, "up");
        var nextUp = MitCadCameraRoll.RotateUp(eye, target, up, clockwise);
        await CallToolAsync("ui_camera", new { eye, target, up = nextUp }, token)
            .ConfigureAwait(false);
        return true;
    }

    private static double[] ReadVector(JsonElement camera, string name)
    {
        var array = camera.GetProperty(name);
        if (array.ValueKind != JsonValueKind.Array || array.GetArrayLength() != 3)
            throw new InvalidOperationException("MitCad returned an invalid camera " + name);
        return array.EnumerateArray().Select(value => value.GetDouble()).ToArray();
    }

    private async Task MotionLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            if (!_active)
            {
                if (_connected) await DisconnectAsync().ConfigureAwait(false);
                await Task.Delay(100, token).ConfigureAwait(false);
                continue;
            }
            if (!_connected)
            {
                // EOF leaves the old transport allocated until it is explicitly
                // closed. Never replace it with a new CLI before doing that.
                if (_transport is not null) await DisconnectAsync().ConfigureAwait(false);
                try { await ConnectAsync(token).ConfigureAwait(false); }
                catch (Exception ex) when (ex is IOException or InvalidOperationException or
                    TimeoutException or JsonException or Win32Exception)
                {
                    SetStatus("MitCad bridge unavailable: " + ex.Message);
                    await DisconnectAsync().ConfigureAwait(false);
                    await Task.Delay(_reconnectDelay, token).ConfigureAwait(false);
                    continue;
                }
            }
            MotionFrame frame;
            lock (_motionGate) frame = _motion;
            if (!frame.IsZero || !_lastSent.IsZero)
            {
                try
                {
                    await CallToolAsync("ui_navigate", new
                    {
                        axes = MitCadAxisMapping.ToViewAxes(frame)
                    }, token).ConfigureAwait(false);
                    _lastSent = frame;
                }
                catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException or JsonException)
                {
                    SetStatus("MitCad navigation disconnected: " + ex.Message);
                    await DisconnectAsync().ConfigureAwait(false);
                }
            }
            await Task.Delay(33, token).ConfigureAwait(false);
        }
    }

    private async Task ContextLoopAsync(CancellationToken token)
    {
        while (!token.IsCancellationRequested)
        {
            if (_active && _connected && _supportsState)
            {
                try
                {
                    var transport = _transport;
                    var result = await CallToolAsync("ui_state", new { }, token)
                        .ConfigureAwait(false);
                    // A focus change or reconnect may finish while ui_state is
                    // pending. Never restore a context from the old session.
                    if (_active && _connected && ReferenceEquals(_transport, transport))
                        SetContext(ContextFromState(result));
                    else SetContext(string.Empty);
                }
                catch (Exception ex) when (ex is IOException or InvalidOperationException or
                    TimeoutException or JsonException or KeyNotFoundException)
                {
                    SetContext(string.Empty);
                }
            }
            else SetContext(string.Empty);
            await Task.Delay(350, token).ConfigureAwait(false);
        }
    }

    internal static string ContextFromState(JsonElement result)
    {
        if (!result.TryGetProperty("structuredContent", out var state) ||
            !state.TryGetProperty("sketch", out var sketch) ||
            sketch.ValueKind != JsonValueKind.Object) return string.Empty;
        return "mitcad.sketch";
    }

    private void SetContext(string context)
    {
        if (string.Equals(Volatile.Read(ref _context), context, StringComparison.Ordinal)) return;
        Volatile.Write(ref _context, context);
        ContextChanged?.Invoke(context);
    }

    private async Task ConnectAsync(CancellationToken token)
    {
        var transport = _createTransport();
        _transport = transport;
        _readLoop = ReadOutputAsync(transport, _stop.Token);
        _ = DrainErrorsAsync(transport, _stop.Token);

        var initialization = await RequestAsync("initialize", new
        {
            protocolVersion = "2025-11-25",
            capabilities = new { },
            clientInfo = new { name = "OpenSPMouse", version = "0.1.0" }
        }, token).ConfigureAwait(false);
        if (!initialization.TryGetProperty("protocolVersion", out var negotiated)
            || negotiated.GetString() != "2025-11-25")
            throw new InvalidOperationException("MitCad negotiated an unsupported MCP version");
        await SendNotificationAsync("notifications/initialized", token).ConfigureAwait(false);
        var tools = await RequestAsync("tools/list", new { }, token).ConfigureAwait(false);
        if (!tools.TryGetProperty("tools", out var list) || list.ValueKind != JsonValueKind.Array)
            throw new InvalidOperationException("MitCad returned no MCP tool list");
        var names = list.EnumerateArray().Select(item => item.GetProperty("name").GetString()).ToHashSet();
        if (!names.Contains("ui_navigate") || !names.Contains("ui_command"))
            throw new InvalidOperationException("MitCad lacks ui_navigate or ui_command; update MitCad");
        _supportsState = names.Contains("ui_state");
        _connected = true;
        SetStatus("MitCad MCP navigation connected; turn off MitCad's physical 3D mouse input");
    }

    private static IMitCadMcpTransport StartProcessTransport()
    {
        var cli = FindCli();
        if (cli is null) throw new InvalidOperationException("mitcad-cli.exe was not found");
        var process = new Process
        {
            StartInfo = new ProcessStartInfo(cli, "mcp --connect")
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true
            }
        };
        try
        {
            if (!process.Start()) throw new IOException("MitCad CLI could not start");
        }
        catch
        {
            process.Dispose();
            throw;
        }
        return new MitCadProcessTransport(process);
    }

    private static string? FindCli()
    {
        var overridePath = Environment.GetEnvironmentVariable("OPENSPMOUSE_MITCAD_CLI");
        if (!string.IsNullOrWhiteSpace(overridePath) && File.Exists(overridePath)) return overridePath;
        // A portable MitCad installation keeps its CLI beside the running GUI.
        // Prefer that copy so the bridge matches the user's current MitCad version.
        foreach (var process in Process.GetProcessesByName("mitcad"))
        {
            using (process)
            {
                try
                {
                    var directory = Path.GetDirectoryName(process.MainModule?.FileName);
                    if (directory is null) continue;
                    var path = Path.Combine(directory, "mitcad-cli.exe");
                    if (File.Exists(path)) return path;
                }
                catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or NotSupportedException) { }
            }
        }
        var paths = new[]
        {
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Mitcad", "bin", "mitcad-cli.exe"),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Mitcad", "bin", "mitcad-cli.exe")
        };
        foreach (var path in paths) if (File.Exists(path)) return path;
        var environmentPath = Environment.GetEnvironmentVariable("PATH") ?? "";
        foreach (var directory in environmentPath.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            var path = Path.Combine(directory.Trim('"'), "mitcad-cli.exe");
            if (File.Exists(path)) return path;
        }
        return null;
    }

    private async Task<JsonElement> CallToolAsync(string name, object arguments, CancellationToken token)
    {
        var result = await RequestAsync("tools/call", new { name, arguments }, token).ConfigureAwait(false);
        if (result.TryGetProperty("isError", out var error) && error.GetBoolean())
            throw new InvalidOperationException($"MitCad rejected {name}");
        return result;
    }

    private async Task<JsonElement> RequestAsync(string method, object parameters, CancellationToken token)
    {
        var transport = _transport ?? throw new IOException("MitCad CLI is not running");
        var id = Interlocked.Increment(ref _nextId);
        var completion = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_pending.TryAdd(id, completion)) throw new InvalidOperationException("Duplicate MCP request id");
        try
        {
            await SendLineAsync(transport, JsonSerializer.Serialize(new
            {
                jsonrpc = "2.0", id, method, @params = parameters
            }), token).ConfigureAwait(false);
            var response = await completion.Task.WaitAsync(_requestTimeout, token).ConfigureAwait(false);
            if (response.TryGetProperty("error", out var error))
                throw new InvalidOperationException("MitCad MCP error: " + error.ToString());
            return response.GetProperty("result");
        }
        finally { _pending.TryRemove(id, out _); }
    }

    private Task SendNotificationAsync(string method, CancellationToken token)
    {
        var transport = _transport ?? throw new IOException("MitCad CLI is not running");
        return SendLineAsync(transport, JsonSerializer.Serialize(new { jsonrpc = "2.0", method }), token);
    }

    private async Task SendLineAsync(IMitCadMcpTransport transport, string line, CancellationToken token)
    {
        await _writeGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            await transport.Input.WriteLineAsync(line.AsMemory(), token).ConfigureAwait(false);
            await transport.Input.FlushAsync(token).ConfigureAwait(false);
        }
        finally { _writeGate.Release(); }
    }

    private async Task ReadOutputAsync(IMitCadMcpTransport transport, CancellationToken token)
    {
        try
        {
            while (await transport.Output.ReadLineAsync(token).ConfigureAwait(false) is { } line)
            {
                try
                {
                    using var document = JsonDocument.Parse(line);
                    var response = document.RootElement;
                    if (!response.TryGetProperty("id", out var idValue) || !idValue.TryGetInt64(out var id)) continue;
                    if (_pending.TryGetValue(id, out var completion)) completion.TrySetResult(response.Clone());
                }
                catch (JsonException) { }
            }
        }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (IOException) { }
        finally
        {
            foreach (var pending in _pending.Values)
                pending.TrySetException(new IOException("MitCad MCP connection closed"));
            _connected = false;
            SetStatus("MitCad MCP connection closed");
        }
    }

    private static async Task DrainErrorsAsync(IMitCadMcpTransport transport, CancellationToken token)
    {
        try { while (await transport.Error.ReadLineAsync(token).ConfigureAwait(false) is not null) { } }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
        catch (IOException) { }
    }

    private async Task DisconnectAsync()
    {
        _connected = false;
        _supportsState = false;
        SetContext(string.Empty);
        _lastSent = MotionFrame.Zero;
        var transport = _transport;
        _transport = null;
        if (transport is not null)
        {
            await transport.DisposeAsync().ConfigureAwait(false);
            if (_readLoop is not null)
            {
                try { await _readLoop.ConfigureAwait(false); }
                catch (OperationCanceledException) { }
            }
        }
        ConnectionChanged?.Invoke();
    }

    private void SetStatus(string message)
    {
        Volatile.Write(ref _status, message);
        ConnectionChanged?.Invoke();
    }

    public async ValueTask DisposeAsync()
    {
        _stop.Cancel();
        if (_loop is not null)
        {
            try { await _loop.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        if (_contextLoop is not null)
        {
            try { await _contextLoop.ConfigureAwait(false); }
            catch (OperationCanceledException) { }
        }
        await DisconnectAsync().ConfigureAwait(false);
        _commandGate.Dispose();
        _writeGate.Dispose();
        _stop.Dispose();
    }
}

internal interface IMitCadMcpTransport : IAsyncDisposable
{
    TextReader Output { get; }
    TextWriter Input { get; }
    TextReader Error { get; }
}

internal sealed class MitCadProcessTransport(Process process) : IMitCadMcpTransport
{
    public TextReader Output => process.StandardOutput;
    public TextWriter Input => process.StandardInput;
    public TextReader Error => process.StandardError;

    public async ValueTask DisposeAsync()
    {
        try
        {
            if (!process.HasExited)
            {
                process.Kill(entireProcessTree: true);
                // Kill requests termination asynchronously. Wait before starting
                // a replacement CLI so two clients never own one MitCad session.
                await process.WaitForExitAsync().ConfigureAwait(false);
            }
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception) { }
        finally { process.Dispose(); }
    }
}
