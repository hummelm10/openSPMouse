using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using OpenSPMouse.App.Integrations;
using OpenSPMouse.Core;

namespace OpenSPMouse.Tests.Integrations;

public class SolidCraftBridgeTests
{
    [Fact]
    public async Task InvalidHelloJsonShapesDoNotStopBridgeListener()
    {
        await using var bridge = new SolidCraftBridge(0);
        await bridge.StartAsync(CancellationToken.None);
        foreach (var invalid in new[]
        {
            "[]", "\"hello\"", "{", "{\"t\":1,\"app\":\"solidcraft\"}",
            "{\"t\":\"hello\",\"app\":1}"
        })
        {
            using var rejected = new TcpClient();
            await rejected.ConnectAsync(IPAddress.Loopback, bridge.BoundPort);
            await using var rejectedStream = rejected.GetStream();
            await using var rejectedWriter = new StreamWriter(rejectedStream,
                new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
            await rejectedWriter.WriteLineAsync(invalid);
        }

        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, bridge.BoundPort);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true)
            { AutoFlush = true };
        await writer.WriteLineAsync("{\"t\":\"hello\",\"app\":\"solidcraft\"}");
        await ReadUntilAsync(reader, "hello");
        await ReadUntilAsync(reader, "motion");
        bridge.UpdateMotion(new MotionFrame(0.3, 0, 0, 0, 0, 0));
        var motion = await ReadUntilAsync(reader, "motion");
        Assert.Equal(0.3, motion.GetProperty("tx").GetDouble());
    }

    [Fact]
    public async Task OversizedHelloCannotBlockTheNextValidSolidCraftSession()
    {
        await using var bridge = new SolidCraftBridge(0);
        await bridge.StartAsync(CancellationToken.None);
        using (var rejected = new TcpClient())
        {
            await rejected.ConnectAsync(IPAddress.Loopback, bridge.BoundPort);
            await using var rejectedWriter = new StreamWriter(rejected.GetStream(),
                new UTF8Encoding(false), leaveOpen: true) { AutoFlush = true };
            await rejectedWriter.WriteLineAsync(new string('x', 4097));
        }

        using var valid = new TcpClient();
        await valid.ConnectAsync(IPAddress.Loopback, bridge.BoundPort);
        await using var stream = valid.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false),
            leaveOpen: true) { AutoFlush = true };
        await writer.WriteLineAsync("{\"t\":\"hello\",\"app\":\"solidcraft\"}");
        await ReadUntilAsync(reader, "hello");
        await ReadUntilAsync(reader, "motion");
        Assert.True(bridge.IsConnected);
    }

    [Fact]
    public async Task OversizedInputAfterHelloRevokesTheConnectedSession()
    {
        await using var bridge = new SolidCraftBridge(0);
        var disconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var seenConnected = false;
        bridge.ConnectionChanged += () =>
        {
            if (bridge.IsConnected) seenConnected = true;
            else if (seenConnected) disconnected.TrySetResult();
        };
        await bridge.StartAsync(CancellationToken.None);

        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, bridge.BoundPort);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false),
            leaveOpen: true) { AutoFlush = true };
        await writer.WriteLineAsync("{\"t\":\"hello\",\"app\":\"solidcraft\"}");
        await ReadUntilAsync(reader, "hello");
        await ReadUntilAsync(reader, "motion");
        Assert.True(bridge.IsConnected);

        await writer.WriteLineAsync(new string('x', 4097));
        await disconnected.Task.WaitAsync(TimeSpan.FromSeconds(3));
        Assert.False(bridge.IsConnected);
    }

    [Fact]
    public async Task SendsMotionRestAndButtonOverDocumentedProtocol()
    {
        await using var bridge = new SolidCraftBridge(0);
        await bridge.StartAsync(CancellationToken.None);
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, bridge.BoundPort);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        await using var writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true) { AutoFlush = true };
        await writer.WriteLineAsync("{\"t\":\"hello\",\"app\":\"solidcraft\",\"version\":\"test\"}");
        var hello = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(2));
        Assert.Equal("hello", JsonDocument.Parse(hello!).RootElement.GetProperty("t").GetString());

        var ownership = await ReadUntilAsync(reader, "motion");
        Assert.Equal(0, ownership.GetProperty("tx").GetInt32());
        Assert.Equal(0, ownership.GetProperty("rz").GetInt32());

        bridge.UpdateMotion(new MotionFrame(0.25, 0, 0, 0, 0, -0.5));
        var motion = await ReadUntilAsync(reader, "motion");
        Assert.Equal(0.25, motion.GetProperty("tx").GetDouble());
        Assert.Equal(-0.5, motion.GetProperty("rz").GetDouble());

        bridge.ForwardButton(new ButtonEvent(12, true));
        var button = await ReadUntilAsync(reader, "button");
        Assert.Equal(12, button.GetProperty("key").GetInt32());
        Assert.True(button.GetProperty("down").GetBoolean());

        bridge.UpdateMotion(MotionFrame.Zero);
        var rest = await ReadUntilAsync(reader, "rest");
        Assert.Equal("rest", rest.GetProperty("t").GetString());
    }

    [Fact]
    public async Task CommandBurstKeepsBothButtonEdgesAndMotion()
    {
        await using var bridge = new SolidCraftBridge(0);
        var queued = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        bridge.ConnectionChanged += () =>
        {
            if (!bridge.IsConnected) return;
            bridge.ForwardButton(new ButtonEvent(13, true));
            var accepted = true;
            for (var i = 0; i < 100; i++) accepted &= bridge.SendView("top");
            bridge.ForwardButton(new ButtonEvent(13, false));
            bridge.UpdateMotion(new MotionFrame(0.4, 0, 0, 0, 0, 0));
            queued.TrySetResult(accepted);
        };
        await bridge.StartAsync(CancellationToken.None);

        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, bridge.BoundPort);
        await using var stream = client.GetStream();
        using var reader = new StreamReader(stream, Encoding.UTF8, leaveOpen: true);
        await using var writer = new StreamWriter(stream, Encoding.UTF8, leaveOpen: true) { AutoFlush = true };
        await writer.WriteLineAsync("{\"t\":\"hello\",\"app\":\"solidcraft\"}");
        await ReadUntilAsync(reader, "hello");
        Assert.True(await queued.Task.WaitAsync(TimeSpan.FromSeconds(2)));

        var edges = new List<bool>();
        var sawMotion = false;
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        while (edges.Count < 2 || !sawMotion)
        {
            var line = await reader.ReadLineAsync(timeout.Token);
            Assert.NotNull(line);
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            switch (root.GetProperty("t").GetString())
            {
                case "button" when root.GetProperty("key").GetInt32() == 13:
                    edges.Add(root.GetProperty("down").GetBoolean());
                    break;
                case "motion":
                    sawMotion = root.GetProperty("tx").GetDouble() == 0.4;
                    break;
            }
        }
        Assert.Equal(new[] { true, false }, edges);
    }

    [Fact]
    public async Task ReconnectDoesNotReplayPreviousSessionCommands()
    {
        await using var bridge = new SolidCraftBridge(0);
        using var firstClient = new TcpClient();
        var firstDisconnected = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var connectedSessions = 0;
        bridge.ConnectionChanged += () =>
        {
            if (bridge.IsConnected && ++connectedSessions == 1)
            {
                bridge.ForwardButton(new ButtonEvent(42, true));
                for (var i = 0; i < 100; i++) bridge.SendView("top");
                // Reset before the write loop starts, leaving queued commands to
                // expose any accidental reuse by the next TCP session.
                firstClient.Client.LingerState = new LingerOption(true, 0);
                firstClient.Close();
            }
            else if (!bridge.IsConnected) firstDisconnected.TrySetResult();
        };
        await bridge.StartAsync(CancellationToken.None);

        await firstClient.ConnectAsync(IPAddress.Loopback, bridge.BoundPort);
        await using var firstStream = firstClient.GetStream();
        await using var firstWriter = new StreamWriter(firstStream, Encoding.UTF8, leaveOpen: true) { AutoFlush = true };
        await firstWriter.WriteLineAsync("{\"t\":\"hello\",\"app\":\"solidcraft\"}");
        await firstDisconnected.Task.WaitAsync(TimeSpan.FromSeconds(3));

        using var nextClient = new TcpClient();
        await nextClient.ConnectAsync(IPAddress.Loopback, bridge.BoundPort);
        await using var nextStream = nextClient.GetStream();
        using var nextReader = new StreamReader(nextStream, Encoding.UTF8, leaveOpen: true);
        await using var nextWriter = new StreamWriter(nextStream, Encoding.UTF8, leaveOpen: true) { AutoFlush = true };
        await nextWriter.WriteLineAsync("{\"t\":\"hello\",\"app\":\"solidcraft\"}");
        await ReadUntilAsync(nextReader, "hello");
        var ownership = await ReadUntilAsync(nextReader, "motion");
        Assert.Equal(0, ownership.GetProperty("tx").GetInt32());

        using (var noOldCommand = new CancellationTokenSource(TimeSpan.FromMilliseconds(300)))
            await Assert.ThrowsAnyAsync<OperationCanceledException>(async () =>
                await nextReader.ReadLineAsync(noOldCommand.Token));

        bridge.UpdateMotion(new MotionFrame(0.2, 0, 0, 0, 0, 0));
        var motion = await ReadUntilAsync(nextReader, "motion");
        Assert.Equal(0.2, motion.GetProperty("tx").GetDouble());
    }

    private static async Task<JsonElement> ReadUntilAsync(StreamReader reader, string type)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(3));
        while (true)
        {
            var line = await reader.ReadLineAsync(timeout.Token);
            Assert.NotNull(line);
            using var document = JsonDocument.Parse(line);
            var root = document.RootElement;
            if (root.GetProperty("t").GetString() == type) return root.Clone();
        }
    }
}
