using System.Collections.Concurrent;
using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using OpenSPMouse.App.Integrations;

namespace OpenSPMouse.Tests.Integrations;

public sealed class MitCadMcpBridgeTests
{
    [Theory]
    [InlineData("sketch", true)]
    [InlineData("command", true)]
    [InlineData("pick_plane", false)]
    [InlineData("idle", false)]
    public void SketchContextUsesNonNullSketchEvenWhileCommandPanelIsOpen(
        string mode, bool editingSketch)
    {
        var sketch = editingSketch ? "{\"uid\":\"F2\"}" : "null";
        using var document = JsonDocument.Parse("{\"structuredContent\":{\"mode\":\"" +
            mode + "\",\"sketch\":" + sketch + "}}");
        Assert.Equal(editingSketch ? "mitcad.sketch" : string.Empty,
            MitCadMcpBridge.ContextFromState(document.RootElement));
    }

    [Fact]
    public async Task RibbonPageFollowsTabsAndSketchWithoutLosingTheLastValidTab()
    {
        var fake = new FakeTransport { EnableState = true };
        string? tab = "Solid";
        await using var bridge = new MitCadMcpBridge(() => fake,
            TimeSpan.FromMilliseconds(40), TimeSpan.FromSeconds(1),
            readSelectedTab: () => tab is null ? default :
                MitCadTabDetector.FromTabs([(tab, true)]));
        bridge.SetActive(true);
        await UntilAsync(() => bridge.Context == "mitcad.tab.solid");

        tab = "Surface";
        await UntilAsync(() => bridge.Context == "mitcad.tab.surface");
        tab = null; // Qt temporarily removes the ribbon during a command panel.
        await Task.Delay(450);
        Assert.Equal("mitcad.tab.surface", bridge.Context);

        fake.SketchActive = true;
        tab = "Sketch";
        await UntilAsync(() => bridge.Context == "mitcad.sketch");
        fake.SketchActive = false;
        await UntilAsync(() => bridge.Context == "mitcad.tab.surface");

        tab = "3D Print"; // An unrelated tab must not show Surface tools.
        await UntilAsync(() => bridge.Context == string.Empty);
        bridge.SetActive(false);
        Assert.Equal(string.Empty, bridge.Context);
    }

    [Fact]
    public async Task HandshakeSendsNormalizedCommandAndReportsRejection()
    {
        var fake = new FakeTransport();
        await using var bridge = CreateBridge(() => fake);
        bridge.SetActive(true);
        await UntilAsync(() => bridge.Status.StartsWith("MitCad MCP navigation connected"));

        Assert.True(await bridge.ExecuteCommandAsync("view:top", CancellationToken.None));
        Assert.Contains(fake.Requests, request => IsCommand(request, "view.top"));

        fake.RejectCommands = true;
        Assert.False(await bridge.ExecuteCommandAsync("view:fit", CancellationToken.None));
        Assert.Contains("MitCad command failed", bridge.Status);
        Assert.Contains(fake.Requests, request => IsCommand(request, "view.fit"));
    }

    [Fact]
    public async Task EndOfStreamDisposesOldCliBeforeReconnecting()
    {
        var first = new FakeTransport();
        var second = new FakeTransport();
        var calls = 0;
        await using var bridge = CreateBridge(() =>
            Interlocked.Increment(ref calls) == 1 ? first : second);
        bridge.SetActive(true);
        await UntilAsync(() => bridge.Status.StartsWith("MitCad MCP navigation connected"));

        first.CloseOutput();
        await UntilAsync(() => Volatile.Read(ref calls) >= 2 &&
            bridge.Status.StartsWith("MitCad MCP navigation connected"));

        Assert.True(first.IsDisposed);
        Assert.True(await bridge.ExecuteCommandAsync("top", CancellationToken.None));
        Assert.Contains(second.Requests, request => IsCommand(request, "view.top"));
    }

    [Fact]
    public async Task MissingRequiredToolFailsHandshakeWithoutLeakingCli()
    {
        var transports = new ConcurrentBag<FakeTransport>();
        var statuses = new ConcurrentQueue<string>();
        await using var bridge = CreateBridge(() =>
        {
            var transport = new FakeTransport { OmitNavigateTool = true };
            transports.Add(transport);
            return transport;
        });
        bridge.ConnectionChanged += () => statuses.Enqueue(bridge.Status);
        bridge.SetActive(true);
        await UntilAsync(() => statuses.Any(status =>
            status.Contains("lacks ui_navigate", StringComparison.Ordinal)));
        await UntilAsync(() => transports.Any(transport => transport.IsDisposed));
        Assert.False(await bridge.ExecuteCommandAsync("view.fit", CancellationToken.None));
    }

    [Fact]
    public async Task RollKeysReadAndRotateCameraWithoutChangingEyeOrTarget()
    {
        var fake = new FakeTransport();
        await using var bridge = CreateBridge(() => fake);
        bridge.SetActive(true);
        await UntilAsync(() => bridge.Status.StartsWith("MitCad MCP navigation connected"));

        Assert.True(await bridge.ExecuteCommandAsync("view:roll90", CancellationToken.None));
        Assert.Equal(-1, fake.CameraUp[0], 8);
        Assert.Equal(0, fake.CameraUp[1], 8);
        Assert.True(await bridge.ExecuteCommandAsync("view:roll90-ccw", CancellationToken.None));
        Assert.Equal(0, fake.CameraUp[0], 8);
        Assert.Equal(1, fake.CameraUp[1], 8);
        Assert.Equal(4, fake.Requests.Count(request =>
            request.GetProperty("method").GetString() == "tools/call" &&
            request.GetProperty("params").GetProperty("name").GetString() == "ui_camera"));
    }

    [Fact]
    public async Task StandardViewStreamsAnExactPoseWithoutCallingTheJumpingViewCommand()
    {
        var fake = new FakeTransport { EnableAnimation = true };
        await using var bridge = CreateBridge(() => fake);
        bridge.SetActive(true);
        await UntilAsync(() => bridge.Status.StartsWith("MitCad MCP navigation connected"));

        Assert.True(await bridge.ExecuteCommandAsync("view:front", CancellationToken.None));
        Assert.DoesNotContain(fake.Requests, request => IsCommand(request, "view.front"));
        Assert.Contains(fake.Requests, request => IsTool(request, "model_render"));
        var poses = fake.Requests.Where(request => IsTool(request, "ui_camera") &&
            request.GetProperty("params").GetProperty("arguments")
                .TryGetProperty("motion", out _)).ToArray();
        Assert.True(poses.Length >= 2);
        Assert.Contains(poses, request => CameraMotion(request) == "move");
        Assert.Equal("end", CameraMotion(poses[^1]));
        Assert.Equal(new[] { 0d, -10d, 0d }, fake.CameraEye);
    }

    [Fact]
    public async Task FitUsesSelectedBoundsAndKeepsTheCurrentDirection()
    {
        var fake = new FakeTransport { EnableAnimation = true, SelectionBounds = true };
        await using var bridge = CreateBridge(() => fake);
        bridge.SetActive(true);
        await UntilAsync(() => bridge.Status.StartsWith("MitCad MCP navigation connected"));

        Assert.True(await bridge.ExecuteCommandAsync("fit", CancellationToken.None));
        var render = fake.Requests.Single(request => IsTool(request, "model_render"));
        var arguments = render.GetProperty("params").GetProperty("arguments");
        Assert.Equal(JsonValueKind.Object, arguments.GetProperty("view").ValueKind);
        Assert.Equal(new[] { 1d, 2d, 3d }, arguments.GetProperty("fit")
            .GetProperty("min").EnumerateArray().Select(item => item.GetDouble()));
        Assert.Equal("end", CameraMotion(fake.Requests.Last(request =>
            IsTool(request, "ui_camera") && request.GetProperty("params")
                .GetProperty("arguments").TryGetProperty("motion", out _))));
    }

    [Fact]
    public async Task RefusedPoseStreamingFallsBackToTheNativeViewCommand()
    {
        var fake = new FakeTransport { EnableAnimation = true, RejectStream = true };
        await using var bridge = CreateBridge(() => fake);
        bridge.SetActive(true);
        await UntilAsync(() => bridge.Status.StartsWith("MitCad MCP navigation connected"));

        Assert.True(await bridge.ExecuteCommandAsync("front", CancellationToken.None));
        Assert.Contains(fake.Requests, request => IsCommand(request, "view.front"));
    }

    [Fact]
    public async Task RefusedRollStreamFallsBackToSingleCameraSet()
    {
        var fake = new FakeTransport { EnableAnimation = true, RejectStream = true };
        await using var bridge = CreateBridge(() => fake);
        bridge.SetActive(true);
        await UntilAsync(() => bridge.Status.StartsWith("MitCad MCP navigation connected"));

        Assert.True(await bridge.ExecuteCommandAsync("view:roll90", CancellationToken.None));
        Assert.Equal(new[] { -1d, 0d, 0d }, fake.CameraUp);
        var lastCamera = fake.Requests.Last(request => IsTool(request, "ui_camera"));
        Assert.False(lastCamera.GetProperty("params").GetProperty("arguments")
            .TryGetProperty("motion", out _));
    }

    [Fact]
    public async Task RollAlsoUsesThePoseStreamWithoutChangingThePivot()
    {
        var fake = new FakeTransport { EnableAnimation = true };
        await using var bridge = CreateBridge(() => fake);
        bridge.SetActive(true);
        await UntilAsync(() => bridge.Status.StartsWith("MitCad MCP navigation connected"));

        Assert.True(await bridge.ExecuteCommandAsync("view:roll90", CancellationToken.None));
        Assert.Equal(new[] { 0d, 0d, 10d }, fake.CameraEye);
        Assert.Equal(new[] { 0d, 0d, 0d }, fake.CameraTarget);
        Assert.Equal(new[] { -1d, 0d, 0d }, fake.CameraUp);
        Assert.Equal("end", CameraMotion(fake.Requests.Last(request =>
            IsTool(request, "ui_camera") && request.GetProperty("params")
                .GetProperty("arguments").TryGetProperty("motion", out _))));
    }

    [Fact]
    public async Task CapMotionSettlesTheCurrentPoseBeforeNavigating()
    {
        var fake = new FakeTransport { EnableAnimation = true };
        await using var bridge = CreateBridge(() => fake,
            TimeSpan.FromMilliseconds(300));
        bridge.SetActive(true);
        await UntilAsync(() => bridge.Status.StartsWith("MitCad MCP navigation connected"));

        var view = bridge.ExecuteCommandAsync("front", CancellationToken.None);
        await UntilAsync(() => fake.Requests.Any(request =>
            IsTool(request, "ui_camera") &&
            request.GetProperty("params").GetProperty("arguments")
                .TryGetProperty("motion", out var motion) && motion.GetString() == "move"));
        bridge.UpdateMotion(new OpenSPMouse.Core.MotionFrame(0.2, 0, 0, 0, 0, 0));
        Assert.True(await view);
        await UntilAsync(() => fake.Requests.Any(request => IsTool(request, "ui_navigate")));
        var requests = fake.Requests.ToArray();
        var endIndex = Array.FindIndex(requests, request =>
            IsTool(request, "ui_camera") &&
            request.GetProperty("params").GetProperty("arguments")
                .TryGetProperty("motion", out var motion) && motion.GetString() == "end");
        var navigateIndex = Array.FindIndex(requests, request => IsTool(request, "ui_navigate"));
        Assert.True(endIndex >= 0 && navigateIndex > endIndex);
        Assert.False(requests[endIndex].GetProperty("params").GetProperty("arguments")
            .TryGetProperty("eye", out _));
        Assert.False(fake.CameraEye.SequenceEqual(new[] { 0d, -10d, 0d }));
    }

    private static MitCadMcpBridge CreateBridge(Func<IMitCadMcpTransport> factory,
        TimeSpan? viewDuration = null) =>
        new(factory, TimeSpan.FromMilliseconds(40), TimeSpan.FromSeconds(1),
            viewDuration ?? TimeSpan.FromMilliseconds(50));

    private static bool IsTool(JsonElement request, string name) =>
        request.GetProperty("method").GetString() == "tools/call" &&
        request.GetProperty("params").GetProperty("name").GetString() == name;

    private static string? CameraMotion(JsonElement request) => request.GetProperty("params")
        .GetProperty("arguments").GetProperty("motion").GetString();

    private static bool IsCommand(JsonElement request, string command)
    {
        return request.GetProperty("method").GetString() == "tools/call" &&
            request.GetProperty("params").GetProperty("name").GetString() == "ui_command" &&
            request.GetProperty("params").GetProperty("arguments").GetProperty("id").GetString() == command;
    }

    private static async Task UntilAsync(Func<bool> ready)
    {
        // Cold Windows CI runners can delay the fake process and its first
        // poll without changing the bridge behavior under test.
        var stop = Environment.TickCount64 + 8000;
        while (!ready())
        {
            if (Environment.TickCount64 >= stop)
                throw new TimeoutException("MitCad fake CLI did not reach the expected state.");
            await Task.Delay(10);
        }
    }

    private sealed class FakeTransport : IMitCadMcpTransport
    {
        private readonly Channel<string> _output = Channel.CreateUnbounded<string>();
        public ConcurrentQueue<JsonElement> Requests { get; } = new();
        public bool RejectCommands { get; set; }
        public bool OmitNavigateTool { get; set; }
        public bool EnableAnimation { get; set; }
        public bool EnableState { get; set; }
        public bool SketchActive { get; set; }
        public bool SelectionBounds { get; set; }
        public bool RejectStream { get; set; }
        public bool IsDisposed { get; private set; }
        public double[] CameraUp { get; private set; } = [0, 1, 0];
        public double[] CameraEye { get; private set; } = [0, 0, 10];
        public double[] CameraTarget { get; private set; } = [0, 0, 0];
        public double CameraHeight { get; private set; } = 10;
        public TextReader Output { get; }
        public TextWriter Input { get; }
        public TextReader Error => TextReader.Null;

        public FakeTransport()
        {
            Output = new ChannelReader(_output.Reader);
            Input = new CallbackWriter(HandleInput);
        }

        public void CloseOutput() => _output.Writer.TryComplete();

        private void HandleInput(string line)
        {
            using var document = JsonDocument.Parse(line);
            var request = document.RootElement;
            if (!request.TryGetProperty("id", out var id)) return;
            Requests.Enqueue(request.Clone());
            var method = request.GetProperty("method").GetString();
            object result = method switch
            {
                "initialize" => new { protocolVersion = "2025-11-25" },
                "tools/list" => new { tools = (OmitNavigateTool
                    ? new[] { "ui_command" }
                    : EnableAnimation
                        ? new[] { "ui_command", "ui_navigate", "ui_camera", "ui_bounds",
                            "model_render", "document_list" }
                        : new[] { "ui_command", "ui_navigate" })
                    .Concat(EnableState ? ["ui_state"] : [])
                    .Select(name => new { name }).ToArray() },
                "tools/call" => ToolResult(request),
                _ => new { }
            };
            _output.Writer.TryWrite(JsonSerializer.Serialize(new
            {
                jsonrpc = "2.0", id = id.GetInt64(), result
            }));
        }

        private object ToolResult(JsonElement request)
        {
            var parameters = request.GetProperty("params");
            var name = parameters.GetProperty("name").GetString();
            var arguments = parameters.GetProperty("arguments");
            if (name == "ui_state") return new
            {
                isError = false,
                structuredContent = new
                {
                    sketch = SketchActive ? new { uid = "test-sketch" } : null
                }
            };
            if (name == "document_list") return new
            {
                isError = false,
                structuredContent = new { documents = new[] { new { document = "test-doc", active = true } } }
            };
            if (name == "ui_bounds")
            {
                var selected = arguments.GetProperty("of").GetString() == "selection";
                object? box = selected && SelectionBounds
                    ? new { min = new[] { 1d, 2d, 3d }, max = new[] { 4d, 5d, 6d } }
                    : selected ? null
                    : new { min = new[] { -1d, -1d, -1d }, max = new[] { 1d, 1d, 1d } };
                return new { isError = false, structuredContent = new
                    { count = box is null ? 0 : 1, bounds = box } };
            }
            if (name == "model_render")
            {
                var view = arguments.GetProperty("view");
                var front = view.ValueKind == JsonValueKind.String && view.GetString() == "front";
                return new { isError = false, structuredContent = new { camera = new
                {
                    eye = front ? new[] { 0d, -10d, 0d } : CameraEye,
                    target = CameraTarget,
                    up = front ? new[] { 0d, 0d, 1d } : CameraUp,
                    height = front ? 8d : CameraHeight,
                    projection = "orthographic"
                } } };
            }
            if (name != "ui_camera") return new { isError = RejectCommands };
            if (arguments.TryGetProperty("motion", out _) && RejectStream)
                return new { isError = true };
            if (arguments.TryGetProperty("eye", out var newEye))
                CameraEye = newEye.EnumerateArray().Select(item => item.GetDouble()).ToArray();
            if (arguments.TryGetProperty("target", out var newTarget))
                CameraTarget = newTarget.EnumerateArray().Select(item => item.GetDouble()).ToArray();
            if (arguments.TryGetProperty("up", out var newUp))
                CameraUp = newUp.EnumerateArray().Select(item => item.GetDouble()).ToArray();
            if (arguments.TryGetProperty("height", out var newHeight))
                CameraHeight = newHeight.GetDouble();
            return new
            {
                isError = false,
                structuredContent = new
                {
                    changed = newUp.ValueKind == JsonValueKind.Array,
                    camera = new
                    {
                        eye = CameraEye, target = CameraTarget, up = CameraUp,
                        height = CameraHeight, projection = "orthographic",
                        projection_mode = "orthographic"
                    },
                    viewport = new { aspect = 1.6 }
                }
            };
        }

        public ValueTask DisposeAsync()
        {
            IsDisposed = true;
            CloseOutput();
            return ValueTask.CompletedTask;
        }

        private sealed class ChannelReader(System.Threading.Channels.ChannelReader<string> reader) : TextReader
        {
            public override async ValueTask<string?> ReadLineAsync(CancellationToken cancellationToken)
            {
                try { return await reader.ReadAsync(cancellationToken); }
                catch (ChannelClosedException) { return null; }
            }
        }

        private sealed class CallbackWriter(Action<string> callback) : TextWriter
        {
            public override Encoding Encoding => Encoding.UTF8;
            public override Task WriteLineAsync(ReadOnlyMemory<char> buffer,
                CancellationToken cancellationToken = default)
            {
                cancellationToken.ThrowIfCancellationRequested();
                callback(buffer.ToString());
                return Task.CompletedTask;
            }
        }
    }
}
