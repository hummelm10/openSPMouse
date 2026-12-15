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
