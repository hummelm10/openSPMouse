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
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonElement>> _pending = new();
    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private readonly object _motionGate = new();
    private MotionFrame _motion = MotionFrame.Zero;
    private MotionFrame _lastSent = MotionFrame.Zero;
    private Task? _loop;
    private Task? _readLoop;
    private Process? _process;
    private long _nextId;
    private volatile bool _active;
    private volatile bool _connected;
    private string _status = "MitCad MCP: waiting for the application; turn off MitCad's physical 3D mouse input";

    public event Action? ConnectionChanged;
    public string Status => Volatile.Read(ref _status);

    public void SetActive(bool active)
    {
        _active = active;
        if (!active)
        {
            UpdateMotion(MotionFrame.Zero);
            return;
        }
        _loop ??= Task.Run(() => MotionLoopAsync(_stop.Token));
    }

    public void UpdateMotion(MotionFrame frame)
    {
        lock (_motionGate) _motion = frame;
    }

    public async Task<bool> ExecuteCommandAsync(string command, CancellationToken cancellationToken)
    {
        if (!_connected || string.IsNullOrWhiteSpace(command)) return false;
        var id = command.Trim();
        if (id.StartsWith("view:", StringComparison.OrdinalIgnoreCase)) id = "view." + id[5..];
        if (id is "front" or "back" or "left" or "right" or "top" or "bottom" or "iso" or "fit" or "home")
            id = "view." + id;
        try
        {
            var result = await CallToolAsync("ui_command", new { id }, cancellationToken)
                .ConfigureAwait(false);
            return !result.TryGetProperty("isError", out var error) || !error.GetBoolean();
        }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or OperationCanceledException or TimeoutException)
        {
            SetStatus("MitCad command failed: " + ex.Message);
            return false;
        }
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
                try { await ConnectAsync(token).ConfigureAwait(false); }
                catch (Exception ex) when (ex is IOException or InvalidOperationException or TimeoutException or JsonException)
                {
                    SetStatus("MitCad bridge unavailable: " + ex.Message);
                    await DisconnectAsync().ConfigureAwait(false);
                    await Task.Delay(2000, token).ConfigureAwait(false);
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

    private async Task ConnectAsync(CancellationToken token)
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
        if (!process.Start()) throw new IOException("MitCad CLI could not start");
        _process = process;
        _readLoop = ReadOutputAsync(process, _stop.Token);
        _ = DrainErrorsAsync(process, _stop.Token);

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
        _connected = true;
        SetStatus("MitCad MCP navigation connected; turn off MitCad's physical 3D mouse input");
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
        var process = _process ?? throw new IOException("MitCad CLI is not running");
        var id = Interlocked.Increment(ref _nextId);
        var completion = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
        if (!_pending.TryAdd(id, completion)) throw new InvalidOperationException("Duplicate MCP request id");
        try
        {
            await SendLineAsync(process, JsonSerializer.Serialize(new
            {
                jsonrpc = "2.0", id, method, @params = parameters
            }), token).ConfigureAwait(false);
            var response = await completion.Task.WaitAsync(TimeSpan.FromSeconds(3), token).ConfigureAwait(false);
            if (response.TryGetProperty("error", out var error))
                throw new InvalidOperationException("MitCad MCP error: " + error.ToString());
            return response.GetProperty("result");
        }
        finally { _pending.TryRemove(id, out _); }
    }

    private Task SendNotificationAsync(string method, CancellationToken token)
    {
        var process = _process ?? throw new IOException("MitCad CLI is not running");
        return SendLineAsync(process, JsonSerializer.Serialize(new { jsonrpc = "2.0", method }), token);
    }

    private async Task SendLineAsync(Process process, string line, CancellationToken token)
    {
        await _writeGate.WaitAsync(token).ConfigureAwait(false);
        try
        {
            await process.StandardInput.WriteLineAsync(line.AsMemory(), token).ConfigureAwait(false);
            await process.StandardInput.FlushAsync(token).ConfigureAwait(false);
        }
        finally { _writeGate.Release(); }
    }

    private async Task ReadOutputAsync(Process process, CancellationToken token)
    {
        try
        {
            while (await process.StandardOutput.ReadLineAsync(token).ConfigureAwait(false) is { } line)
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
        finally
        {
            foreach (var pending in _pending.Values)
                pending.TrySetException(new IOException("MitCad MCP connection closed"));
            _connected = false;
            SetStatus("MitCad MCP connection closed");
        }
    }

    private static async Task DrainErrorsAsync(Process process, CancellationToken token)
    {
        try { while (await process.StandardError.ReadLineAsync(token).ConfigureAwait(false) is not null) { } }
        catch (OperationCanceledException) { }
        catch (ObjectDisposedException) { }
    }

    private async Task DisconnectAsync()
    {
        _connected = false;
        _lastSent = MotionFrame.Zero;
        var process = _process;
        _process = null;
        if (process is not null)
        {
            try { if (!process.HasExited) process.Kill(entireProcessTree: true); }
            catch (InvalidOperationException) { }
            if (_readLoop is not null)
            {
                try { await _readLoop.ConfigureAwait(false); }
                catch (OperationCanceledException) { }
            }
            process.Dispose();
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
        await DisconnectAsync().ConfigureAwait(false);
        _writeGate.Dispose();
        _stop.Dispose();
    }
}
