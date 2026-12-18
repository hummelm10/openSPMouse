using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using OpenSPMouse.App.Integrations;

namespace OpenSPMouse.Tests.Integrations;

public sealed class SolidCraftControlClientTests
{
    [Theory]
    [InlineData("MODEL", "solidcraft.tab.solid")]
    [InlineData("SURFACE", "solidcraft.tab.surface")]
    [InlineData("SKETCH", "solidcraft.sketch")]
    [InlineData("ASSEMBLE", "solidcraft.tab.assemble")]
    [InlineData("INSERT", "solidcraft.tab.insert")]
    [InlineData("INSPECT", "solidcraft.tab.inspect")]
    [InlineData("ANNOTATE", "solidcraft.tab.annotate")]
    [InlineData("MANAGE", "solidcraft.tab.manage")]
    [InlineData("VIEW", "solidcraft.tab.view")]
    [InlineData("SHEET METAL", "solidcraft.tab.sheetmetal")]
    [InlineData("WELDMENTS", "solidcraft.tab.weldments")]
    [InlineData("UNKNOWN", "")]
    public void MapsInstalledDesignTabs(string tab, string expected) =>
        Assert.Equal(expected, SolidCraftControlClient.ContextForTab(tab));

    [Theory]
    [InlineData("null")]
    [InlineData("[]")]
    [InlineData("\"unexpected\"")]
    [InlineData("{}")]
    [InlineData("{\"ui\":null}")]
    [InlineData("{\"ui\":{}}")]
    [InlineData("{\"ui\":{\"tab\":null}}")]
    [InlineData("{\"ui\":{\"tab\":42}}")]
    public void MissingOrMalformedTabDoesNotThrowOrKeepStaleContext(string json)
    {
        using var parsed = JsonDocument.Parse(json);
        Assert.Equal(string.Empty,
            SolidCraftControlClient.ContextFromInspection(parsed.RootElement));
    }

    [Fact]
    public async Task StartsToolWithTokenAndReadsActiveSketchTab()
    {
        await using var server = new FakeControlServer();
        await using var client = new SolidCraftControlClient(server.Directory,
            TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(20));
        var context = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.ContextChanged += value =>
        {
            if (value == "solidcraft.sketch") context.TrySetResult(value);
        };
        client.SetActive(true);
        Assert.Equal("solidcraft.sketch", await context.Task.WaitAsync(TimeSpan.FromSeconds(8)));

        Assert.Equal(AppCommandOutcome.Accepted,
            await client.StartToolAsync("solid.extrude", CancellationToken.None));
        var request = server.Requests.First(item => item.GetProperty("method").GetString() == "ui.start");
        Assert.Equal("solid.extrude", request.GetProperty("params").GetProperty("command").GetString());
        Assert.False(request.GetProperty("params").TryGetProperty("params", out _));
        Assert.Equal(FakeControlServer.Token, request.GetProperty("token").GetString());
        Assert.Equal(AppCommandOutcome.Accepted,
            await client.StartToolAsync("solid.press_pull", CancellationToken.None));
        client.SetActive(false);
        Assert.Equal(string.Empty, client.Context);
    }

    [Theory]
    [InlineData("front", 0, -1, 0)]
    [InlineData("top", 0, 0, 1)]
    [InlineData("right", 1, 0, 0)]
    public async Task StandardViewUsesFittedNavigation(string view, int x, int y, int z)
    {
        await using var server = new FakeControlServer();
        await using var client = new SolidCraftControlClient(server.Directory,
            TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(20));
        Assert.Equal(AppCommandOutcome.Accepted,
            await client.SendViewAsync(view, CancellationToken.None));
        var request = server.Requests.Single(item => item.GetProperty("method").GetString() ==
            "engine.execute");
        var parameters = request.GetProperty("params").GetProperty("params");
        Assert.Equal("view.navigate", request.GetProperty("params").GetProperty("command").GetString());
        Assert.True(parameters.GetProperty("fit").GetBoolean());
        Assert.Equal([x, y, z], parameters.GetProperty("direction").EnumerateArray()
            .Select(item => item.GetInt32()).ToArray());
        Assert.Equal(25, parameters.GetProperty("camera").GetProperty("distance").GetDouble());
    }

    [Theory]
    [InlineData(true, "clockwise")]
    [InlineData(false, "counterclockwise")]
    public async Task RollUsesExactQuarterTurnAction(bool clockwise, string expected)
    {
        await using var server = new FakeControlServer();
        await using var client = new SolidCraftControlClient(server.Directory,
            TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(20));
        Assert.Equal(AppCommandOutcome.Accepted,
            await client.RollQuarterTurnAsync(clockwise, CancellationToken.None));
        var request = server.Requests.Single(item => item.GetProperty("method").GetString() ==
            "engine.execute");
        Assert.Equal(expected, request.GetProperty("params").GetProperty("params")
            .GetProperty("action").GetString());
    }

    [Fact]
    public async Task MissingDiscoveryFileLeavesToolsUnavailable()
    {
        var folder = Path.Combine(Path.GetTempPath(), "openspmouse-control-missing-" + Guid.NewGuid());
        await using var client = new SolidCraftControlClient(folder,
            TimeSpan.FromMilliseconds(100), TimeSpan.FromMilliseconds(20));
        Assert.Equal(AppCommandOutcome.Unavailable,
            await client.StartToolAsync("solid.extrude", CancellationToken.None));
    }

    [Fact]
    public async Task MalformedResponseDoesNotStopContextPolling()
    {
        await using var server = new FakeControlServer();
        server.RawReplies.Enqueue("[]");
        server.RawReplies.Enqueue("\"unexpected\"");
        await using var client = new SolidCraftControlClient(server.Directory,
            TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(20));
        var recovered = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        client.ContextChanged += value =>
        {
            if (value == "solidcraft.sketch") recovered.TrySetResult(value);
        };
        client.SetActive(true);
        // The fake loopback server and first poll can start slowly on cold CI
        // runners. The check is recovery after malformed replies, not latency.
        Assert.Equal("solidcraft.sketch", await recovered.Task.WaitAsync(TimeSpan.FromSeconds(8)));
    }

    [Fact]
    public async Task ToolOutcomeDistinguishesRejectionFromUnconfirmedImmediateCommand()
    {
        await using var server = new FakeControlServer();
        await using var client = new SolidCraftControlClient(server.Directory,
            TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(20));
        server.ToolReplies.Enqueue("""{"ok":true,"result":{"tool":null,"dialog":{"command":"solid.extrude"},"status":{"error":true,"text":"unknown command"},"pending":false,"windows":[]}}""");
        Assert.Equal(AppCommandOutcome.Failed,
            await client.StartToolAsync("solid.extrude", CancellationToken.None));
        server.ToolReplies.Enqueue("""{"ok":true,"result":{"tool":null,"dialog":null,"status":null,"pending":false,"windows":[]}}""");
        Assert.Equal(AppCommandOutcome.Unconfirmed,
            await client.StartToolAsync("timeline.compute_all", CancellationToken.None));
        server.ToolReplies.Enqueue("""{"ok":true,"result":{"tool":null,"dialog":null,"status":null,"pending":false,"windows":[{"id":"parameters"}]}}""");
        Assert.Equal(AppCommandOutcome.Accepted,
            await client.StartToolAsync("parameters.change", CancellationToken.None));
    }

    [Fact]
    public async Task StalePanelAndStatusDoNotConfirmToolStart()
    {
        await using var server = new FakeControlServer();
        await using var client = new SolidCraftControlClient(server.Directory,
            TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(20));
        var same = """{"ok":true,"result":{"ui":{"tab":"MODEL"},"tool":null,"dialog":null,"status":{"error":false,"text":"Analysis on"},"pending":false,"windows":[{"id":"parameters"}]}}""";
        server.RawReplies.Enqueue(same);
        server.ToolReplies.Enqueue(same);
        Assert.Equal(AppCommandOutcome.Unconfirmed,
            await client.StartToolAsync("inspect.draft", CancellationToken.None));
    }

    [Theory]
    [InlineData("[]")]
    [InlineData("\"unexpected\"")]
    public async Task MalformedInspectionResultCannotBreakViewOrRoll(string resultJson)
    {
        await using var server = new FakeControlServer();
        await using var client = new SolidCraftControlClient(server.Directory,
            TimeSpan.FromSeconds(2), TimeSpan.FromMilliseconds(20));
        var response = "{\"ok\":true,\"result\":" + resultJson + "}";
        server.RawReplies.Enqueue(response);
        Assert.Equal(AppCommandOutcome.Failed,
            await client.SendViewAsync("top", CancellationToken.None));
        server.RawReplies.Enqueue(response);
        Assert.Equal(AppCommandOutcome.Failed,
            await client.RollQuarterTurnAsync(true, CancellationToken.None));
    }

    private sealed class FakeControlServer : IAsyncDisposable
    {
        internal const string Token = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";
        private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
        private readonly CancellationTokenSource _stop = new();
        private readonly Task _loop;
        internal readonly ConcurrentQueue<JsonElement> Requests = new();
        internal readonly ConcurrentQueue<string> RawReplies = new();
        internal readonly ConcurrentQueue<string> ToolReplies = new();
        internal string Directory { get; }

        internal FakeControlServer()
        {
            Directory = Path.Combine(Path.GetTempPath(),
                "openspmouse-control-" + Guid.NewGuid());
            System.IO.Directory.CreateDirectory(Directory);
            _listener.Start();
            var port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            File.WriteAllText(Path.Combine(Directory, "current.port"), port.ToString());
            File.WriteAllText(Path.Combine(Directory, port + ".token"), Token);
            _loop = Task.Run(ServeAsync);
        }

        private async Task ServeAsync()
        {
            while (!_stop.IsCancellationRequested)
            {
                TcpClient socket;
                try { socket = await _listener.AcceptTcpClientAsync(_stop.Token); }
                catch (OperationCanceledException) { break; }
                catch (ObjectDisposedException) { break; }
                using (socket)
                await using (var stream = socket.GetStream())
                using (var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true))
                await using (var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true)
                    { AutoFlush = true })
                {
                    var line = await reader.ReadLineAsync(_stop.Token);
                    if (line is null) continue;
                    using var parsed = JsonDocument.Parse(line);
                    var request = parsed.RootElement.Clone();
                    Requests.Enqueue(request);
                    if (RawReplies.TryDequeue(out var rawReply))
                    {
                        await writer.WriteLineAsync(rawReply);
                        continue;
                    }
                    var method = request.GetProperty("method").GetString();
                    if (method == "ui.start" && ToolReplies.TryDequeue(out var toolReply))
                    {
                        await writer.WriteLineAsync(toolReply);
                        continue;
                    }
                    object result = method switch
                    {
                        "ui.inspect" => new
                        {
                            ui = new { tab = "SKETCH" },
                            camera = new { target = new[] { 0, 0, 0 }, yaw = 0, pitch = 0,
                                roll = 0, distance = 25, fov = 0, up = "z", frame = (object?)null }
                        },
                        "ui.start" => new
                        {
                            tool = (string?)null,
                            dialog = new { command = request.GetProperty("params")
                                .GetProperty("command").GetString() == "solid.press_pull"
                                ? "solid.extrude" : request.GetProperty("params")
                                    .GetProperty("command").GetString() },
                            pending = false
                        },
                        _ => new { camera = new { distance = 25 }, fit = true }
                    };
                    await writer.WriteLineAsync(JsonSerializer.Serialize(new { id = 1, ok = true, result }));
                }
            }
        }

        public async ValueTask DisposeAsync()
        {
            _stop.Cancel();
            _listener.Stop();
            try { await _loop; } catch (OperationCanceledException) { }
            _stop.Dispose();
            System.IO.Directory.Delete(Directory, recursive: true);
        }
    }
}
