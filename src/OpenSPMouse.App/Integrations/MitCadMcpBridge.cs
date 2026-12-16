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
    private readonly Func<MitCadTabSelection> _readSelectedTab;
    private readonly TimeSpan _reconnectDelay;
    private readonly TimeSpan _requestTimeout;
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentDictionary<long, TaskCompletionSource<JsonElement>> _pending = new();
    private readonly SemaphoreSlim _writeGate = new(1, 1);
    private readonly SemaphoreSlim _commandGate = new(1, 1);
    private readonly SemaphoreSlim _navigationGate = new(1, 1);
    private readonly object _motionGate = new();
    private readonly object _viewGate = new();
    private readonly TimeSpan _viewDuration;
    private CancellationTokenSource? _viewAnimation;
    private MotionFrame _motion = MotionFrame.Zero;
    private MotionFrame _lastSent = MotionFrame.Zero;
    private Task? _loop;
    private Task? _contextLoop;
    private Task? _readLoop;
    private IMitCadMcpTransport? _transport;
    private long _nextId;
    private int _activationGeneration;
    private volatile bool _active;
    private volatile bool _connected;
    private volatile bool _supportsState;
    private volatile bool _supportsCamera;
    private volatile bool _supportsRender;
    private volatile bool _supportsDocuments;
    private volatile bool _supportsBounds;
    private string _context = string.Empty;
    private string _lastTabContext = string.Empty;
    private string _status = "MitCad MCP: waiting for the application; turn off MitCad's physical 3D mouse input";

    public event Action? ConnectionChanged;
    public event Action<string>? ContextChanged;
    public string Status => Volatile.Read(ref _status);
    public string Context => Volatile.Read(ref _context);

    public MitCadMcpBridge() : this(StartProcessTransport,
        TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(3),
        TimeSpan.FromMilliseconds(400)) { }

    internal MitCadMcpBridge(Func<IMitCadMcpTransport> createTransport,
        TimeSpan reconnectDelay, TimeSpan requestTimeout, TimeSpan? viewDuration = null,
        Func<MitCadTabSelection>? readSelectedTab = null)
    {
        _createTransport = createTransport ?? throw new ArgumentNullException(nameof(createTransport));
        _readSelectedTab = readSelectedTab ?? MitCadTabDetector.ReadSelectedTab;
        if (reconnectDelay <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(reconnectDelay));
        if (requestTimeout <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(requestTimeout));
        _reconnectDelay = reconnectDelay;
        _requestTimeout = requestTimeout;
        _viewDuration = viewDuration ?? TimeSpan.FromMilliseconds(400);
        if (_viewDuration <= TimeSpan.Zero)
            throw new ArgumentOutOfRangeException(nameof(viewDuration));
    }

    public void SetActive(bool active)
    {
        if (_active != active) Interlocked.Increment(ref _activationGeneration);
        _active = active;
        if (!active)
        {
            CancelViewAnimation();
            UpdateMotion(MotionFrame.Zero);
            Volatile.Write(ref _lastTabContext, string.Empty);
            SetContext(string.Empty);
            return;
        }
        _loop ??= Task.Run(() => MotionLoopAsync(_stop.Token));
        _contextLoop ??= Task.Run(() => ContextLoopAsync(_stop.Token));
    }

    public void UpdateMotion(MotionFrame frame)
    {
        if (!frame.IsZero) CancelViewAnimation();
        lock (_motionGate) _motion = frame;
    }

    public async Task<bool> ExecuteCommandAsync(string command, CancellationToken cancellationToken)
    {
        if (!_connected || string.IsNullOrWhiteSpace(command)) return false;
        var id = command.Trim();
        // A new view or tool takes over the previous view transition promptly.
        CancelViewAnimation();
        try
        {
            await _commandGate.WaitAsync(cancellationToken).ConfigureAwait(false);
            CancellationTokenSource? viewCancellation = null;
            try
            {
                if (id is "view:roll90" or "view.roll90" or "roll90" or
                    "view:roll90-ccw" or "view.roll90-ccw" or "roll90-ccw" ||
                    id.StartsWith("view:", StringComparison.OrdinalIgnoreCase) ||
                    id.StartsWith("view.", StringComparison.OrdinalIgnoreCase) ||
                    id is "front" or "back" or "left" or "right" or "top" or
                        "bottom" or "iso" or "fit" or "home")
                {
                    viewCancellation = CancellationTokenSource.CreateLinkedTokenSource(
                        cancellationToken, _stop.Token);
                    lock (_viewGate) _viewAnimation = viewCancellation;
                }
                var viewToken = viewCancellation?.Token ?? cancellationToken;
                if (id is "view:roll90" or "view.roll90" or "roll90")
                    return await RollCameraAsync(clockwise: true, viewToken)
                        .ConfigureAwait(false);
                if (id is "view:roll90-ccw" or "view.roll90-ccw" or "roll90-ccw")
                    return await RollCameraAsync(clockwise: false, viewToken)
                        .ConfigureAwait(false);
                if (id.StartsWith("view:", StringComparison.OrdinalIgnoreCase))
                    id = "view." + id[5..];
                if (id is "front" or "back" or "left" or "right" or "top" or
                    "bottom" or "iso" or "fit" or "home")
                    id = "view." + id;
                if (id is "view.front" or "view.back" or "view.left" or "view.right" or
                    "view.top" or "view.bottom" or "view.iso" or "view.fit" or "view.home")
                {
                    var animated = await TryAnimateStandardViewAsync(id[5..], viewToken)
                        .ConfigureAwait(false);
                    if (animated.HasValue) return animated.Value;
                }
                await CallToolAsync("ui_command", new { id }, viewToken)
                    .ConfigureAwait(false);
                return true;
            }
            finally
            {
                if (viewCancellation is not null)
                {
                    lock (_viewGate)
                    {
                        if (ReferenceEquals(_viewAnimation, viewCancellation))
                            _viewAnimation = null;
                    }
                    viewCancellation.Dispose();
                }
                _commandGate.Release();
            }
        }
        catch (OperationCanceledException) { return false; }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or
            TimeoutException or JsonException or KeyNotFoundException or ArgumentException)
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
        if (_supportsCamera && camera.TryGetProperty("height", out var heightValue) &&
            heightValue.TryGetDouble(out var height) && height > 0)
        {
            var from = new MitCadCameraPose(eye, target, up, height);
            var to = new MitCadCameraPose(eye, target, nextUp, height);
            var streamed = await StreamCameraAsync(from, to, null, _transport, token)
                .ConfigureAwait(false);
            if (streamed.HasValue) return streamed.Value;
        }
        // Earlier MitCad versions may lack streamed poses. Keep the original
        // quarter-turn behavior while preserving eye, target and framing.
        await CallToolAsync("ui_camera", new { eye, target, up = nextUp }, token)
            .ConfigureAwait(false);
        return true;
    }

    private void CancelViewAnimation()
    {
        lock (_viewGate) _viewAnimation?.Cancel();
    }

    private async Task<bool?> TryAnimateStandardViewAsync(string view, CancellationToken token)
    {
        if (!_supportsCamera || !_supportsRender || !_supportsDocuments ||
            (view == "fit" && !_supportsBounds)) return null;
        var transport = _transport;
        if (!_active || !_connected || transport is null) return false;
        string document;
        MitCadCameraPose from;
        MitCadCameraPose to;
        try
        {
            document = await ActiveDocumentAsync(token).ConfigureAwait(false);
            var cameraResult = await CallToolAsync("ui_camera", new { document }, token)
                .ConfigureAwait(false);
            var data = cameraResult.GetProperty("structuredContent");
            var camera = data.GetProperty("camera");
            from = ReadPose(camera);
            var projection = camera.GetProperty("projection").GetString();
            var projectionMode = camera.TryGetProperty("projection_mode", out var mode)
                ? mode.GetString() : projection;
            if (projection is not ("orthographic" or "perspective")) return null;
            // In this mode MitCad switches projection at the face direction.
            // A pose stream cannot change projection, so keep its native command.
            if (projectionMode == "perspective_orthographic_faces" && view != "fit")
                return null;

            object fit = "all";
            if (_supportsBounds && view != "home")
            {
                if (view == "fit")
                    fit = await FitBoundsAsync(document, "selection", token)
                        .ConfigureAwait(false) ??
                        await FitBoundsAsync(document, "shown", token).ConfigureAwait(false) ?? "all";
                else fit = await FitBoundsAsync(document, "shown", token)
                    .ConfigureAwait(false) ?? "all";
            }
            var aspect = data.TryGetProperty("viewport", out var viewport) &&
                viewport.TryGetProperty("aspect", out var aspectValue) &&
                aspectValue.TryGetDouble(out var value) && double.IsFinite(value) && value > 0
                ? value : 1.6;
            var size = new[] { 256, Math.Clamp((int)Math.Round(256 / aspect), 64, 512) };
            object renderView = view;
            if (view == "fit")
            {
                var cameraView = new Dictionary<string, object>
                {
                    ["eye"] = from.Eye, ["target"] = from.Target, ["up"] = from.Up,
                    ["height"] = from.Height, ["projection"] = projection
                };
                if (camera.TryGetProperty("fov", out var fov) &&
                    fov.TryGetDouble(out var degrees) && degrees is > 1 and < 170)
                    cameraView["fov"] = degrees;
                renderView = cameraView;
            }
            var renderArguments = new Dictionary<string, object>
            {
                ["document"] = document, ["view"] = renderView,
                ["projection"] = projection, ["size"] = size,
                ["max_bytes"] = 32768
            };
            // A saved Home view keeps its stored framing. For other views,
            // fit the visible model or selected geometry as their base keys do.
            if (view != "home") renderArguments["fit"] = fit;
            var render = await CallToolAsync("model_render", renderArguments, token)
                .ConfigureAwait(false);
            var targetCamera = render.GetProperty("structuredContent").GetProperty("camera");
            if (targetCamera.TryGetProperty("projection", out var targetProjection) &&
                targetProjection.GetString() != projection) return null;
            to = ReadPose(targetCamera);
        }
        catch (Exception ex) when (ex is InvalidOperationException or JsonException or
            KeyNotFoundException or TimeoutException or ArgumentException)
        {
            // Rendering is optional in older/busy MitCad builds. Keep the
            // established native command if no target pose was computed.
            return null;
        }
        if (!_active || !_connected || !ReferenceEquals(_transport, transport)) return false;
        return await StreamCameraAsync(from, to, document, transport, token)
            .ConfigureAwait(false);
    }

    private async Task<string> ActiveDocumentAsync(CancellationToken token)
    {
        var result = await CallToolAsync("document_list", new { }, token)
            .ConfigureAwait(false);
        var documents = result.GetProperty("structuredContent").GetProperty("documents")
            .EnumerateArray().ToArray();
        var active = documents.FirstOrDefault(item =>
            item.TryGetProperty("active", out var value) && value.ValueKind == JsonValueKind.True);
        if (active.ValueKind != JsonValueKind.Object && documents.Length == 1)
            active = documents[0];
        if (active.ValueKind != JsonValueKind.Object ||
            !active.TryGetProperty("document", out var handle) ||
            string.IsNullOrWhiteSpace(handle.GetString()))
            throw new InvalidOperationException("MitCad has no active design");
        return handle.GetString()!;
    }

    private async Task<object?> FitBoundsAsync(string document, string of,
        CancellationToken token)
    {
        var result = await CallToolAsync("ui_bounds", new { document, @of = of }, token)
            .ConfigureAwait(false);
        var data = result.GetProperty("structuredContent");
        if (!data.TryGetProperty("bounds", out var bounds) ||
            bounds.ValueKind != JsonValueKind.Object) return null;
        return new { min = ReadVector(bounds, "min"), max = ReadVector(bounds, "max") };
    }

    private static MitCadCameraPose ReadPose(JsonElement camera)
    {
        var height = camera.GetProperty("height").GetDouble();
        if (!double.IsFinite(height) || height <= 0)
            throw new InvalidOperationException("MitCad returned an invalid camera height");
        return new MitCadCameraPose(ReadVector(camera, "eye"), ReadVector(camera, "target"),
            ReadVector(camera, "up"), height);
    }

    private async Task<bool?> StreamCameraAsync(MitCadCameraPose from,
        MitCadCameraPose to, string? document, IMitCadMcpTransport? transport,
        CancellationToken token)
    {
        if (transport is null) return false;
        var sent = false;
        var ended = false;
        var gateHeld = false;
        try
        {
            // Keep cap navigation behind the stream's final or cancellation
            // frame. Otherwise a late camera pose could undo a fresh cap move.
            await _navigationGate.WaitAsync(token).ConfigureAwait(false);
            gateHeld = true;
            var clock = Stopwatch.StartNew();
            while (clock.Elapsed < _viewDuration)
            {
                token.ThrowIfCancellationRequested();
                if (!_active || !_connected || !ReferenceEquals(_transport, transport))
                    return false;
                var progress = clock.Elapsed.TotalMilliseconds / _viewDuration.TotalMilliseconds;
                var pose = MitCadCameraTransition.Sample(from, to, progress);
                await CallToolAsync("ui_camera", CameraMotionArguments("move", pose, document),
                    token).ConfigureAwait(false);
                sent = true;
                await Task.Delay(TimeSpan.FromMilliseconds(16), token).ConfigureAwait(false);
            }
            token.ThrowIfCancellationRequested();
            if (!_active || !_connected || !ReferenceEquals(_transport, transport))
                return false;
            await CallToolAsync("ui_camera", CameraMotionArguments("end", to, document),
                token).ConfigureAwait(false);
            ended = true;
            return true;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested)
        {
            // The finally block settles at the last drawn pose before cap
            // navigation or the next key takes over.
            return sent && _active && _connected;
        }
        catch (InvalidOperationException) when (!sent)
        {
            // A MitCad build can list ui_camera without supporting pose
            // streaming. Let the caller use its older instant view command.
            return null;
        }
        finally
        {
            // Also cover focus/transport changes that the guard above notices
            // before a cancellation callback arrives. A closed connection
            // settles its own stream, so only write to the same live one.
            if (sent && !ended && gateHeld && _connected &&
                ReferenceEquals(_transport, transport))
                await EndInterruptedStreamAsync(document).ConfigureAwait(false);
            if (gateHeld) _navigationGate.Release();
        }
    }

    private async Task EndInterruptedStreamAsync(string? document)
    {
        var arguments = new Dictionary<string, object> { ["motion"] = "end" };
        if (document is not null) arguments["document"] = document;
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_stop.Token);
        timeout.CancelAfter(TimeSpan.FromSeconds(1));
        try { await CallToolAsync("ui_camera", arguments, timeout.Token).ConfigureAwait(false); }
        catch (Exception ex) when (ex is IOException or InvalidOperationException or
            OperationCanceledException or TimeoutException or JsonException) { }
    }

    private static object CameraMotionArguments(string motion, MitCadCameraPose pose,
        string? document)
    {
        var values = new Dictionary<string, object>
        {
            ["motion"] = motion, ["eye"] = pose.Eye,
            ["target"] = pose.Target, ["up"] = pose.Up, ["height"] = pose.Height
        };
        if (document is not null) values["document"] = document;
        return values;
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
                    await _navigationGate.WaitAsync(token).ConfigureAwait(false);
                    try
                    {
                        // The cap may have returned to rest while the view
                        // stream held the gate; discard that stale frame.
                        lock (_motionGate) frame = _motion;
                        if (!frame.IsZero || !_lastSent.IsZero)
                        {
                            await CallToolAsync("ui_navigate", new
                            {
                                axes = MitCadAxisMapping.ToViewAxes(frame)
                            }, token).ConfigureAwait(false);
                            _lastSent = frame;
                        }
                    }
                    finally { _navigationGate.Release(); }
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
                    var activationGeneration = Volatile.Read(ref _activationGeneration);
                    var transport = _transport;
                    var result = await CallToolAsync("ui_state", new { }, token)
                        .ConfigureAwait(false);
                    var tab = _readSelectedTab();
                    // A focus change or reconnect may finish while ui_state is
                    // pending. Never restore a context from the old session.
                    if (_active && _connected && ReferenceEquals(_transport, transport) &&
                        activationGeneration == Volatile.Read(ref _activationGeneration))
                    {
                        if (tab.HasSelectedTab)
                            Volatile.Write(ref _lastTabContext, tab.Context);
                        var sketchContext = ContextFromState(result);
                        SetContext(sketchContext.Length > 0 ? sketchContext :
                            Volatile.Read(ref _lastTabContext));
                    }
                    else SetContext(string.Empty);
                }
                catch (Exception ex) when (ex is IOException or InvalidOperationException or
                    TimeoutException or JsonException or KeyNotFoundException)
                {
                    SetContext(string.Empty);
                }
            }
            else
            {
                Volatile.Write(ref _lastTabContext, string.Empty);
                SetContext(string.Empty);
            }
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
        _supportsCamera = names.Contains("ui_camera");
        _supportsRender = names.Contains("model_render");
        _supportsDocuments = names.Contains("document_list");
        _supportsBounds = names.Contains("ui_bounds");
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
        CancelViewAnimation();
        _connected = false;
        _supportsState = false;
        _supportsCamera = false;
        _supportsRender = false;
        _supportsDocuments = false;
        _supportsBounds = false;
        Volatile.Write(ref _lastTabContext, string.Empty);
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
