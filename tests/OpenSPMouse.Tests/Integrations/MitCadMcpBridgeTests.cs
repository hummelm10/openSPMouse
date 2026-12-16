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

    private static MitCadMcpBridge CreateBridge(Func<IMitCadMcpTransport> factory) =>
        new(factory, TimeSpan.FromMilliseconds(40), TimeSpan.FromSeconds(1));

    private static bool IsCommand(JsonElement request, string command)
    {
        return request.GetProperty("method").GetString() == "tools/call" &&
            request.GetProperty("params").GetProperty("name").GetString() == "ui_command" &&
            request.GetProperty("params").GetProperty("arguments").GetProperty("id").GetString() == command;
    }

    private static async Task UntilAsync(Func<bool> ready)
    {
        var stop = DateTime.UtcNow + TimeSpan.FromSeconds(3);
        while (!ready())
        {
            if (DateTime.UtcNow >= stop) throw new TimeoutException("MitCad fake CLI did not reach the expected state.");
            await Task.Delay(10);
        }
    }

    private sealed class FakeTransport : IMitCadMcpTransport
    {
        private readonly Channel<string> _output = Channel.CreateUnbounded<string>();
        public ConcurrentQueue<JsonElement> Requests { get; } = new();
        public bool RejectCommands { get; set; }
        public bool OmitNavigateTool { get; set; }
        public bool IsDisposed { get; private set; }
        public double[] CameraUp { get; private set; } = [0, 1, 0];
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
                "tools/list" => new { tools = OmitNavigateTool
                    ? new[] { new { name = "ui_command" } }
                    : new[] { new { name = "ui_command" }, new { name = "ui_navigate" } } },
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
            if (parameters.GetProperty("name").GetString() != "ui_camera")
                return new { isError = RejectCommands };
            var arguments = parameters.GetProperty("arguments");
            if (arguments.TryGetProperty("up", out var newUp))
                CameraUp = newUp.EnumerateArray().Select(item => item.GetDouble()).ToArray();
            return new
            {
                isError = false,
                structuredContent = new
                {
                    changed = newUp.ValueKind == JsonValueKind.Array,
                    camera = new
                    {
                        eye = new[] { 0d, 0d, 10d },
                        target = new[] { 0d, 0d, 0d },
                        up = CameraUp
                    }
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
