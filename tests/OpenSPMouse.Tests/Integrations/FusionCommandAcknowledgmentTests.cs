using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using OpenSPMouse.App.Integrations;

namespace OpenSPMouse.Tests.Integrations;

public class FusionCommandAcknowledgmentTests
{
    [Theory]
    [InlineData("{\"t\":\"command_result\",\"id\":42,\"ok\":true,\"reason\":\"started\"}", AppCommandOutcome.Accepted)]
    [InlineData("{\"t\":\"command_result\",\"id\":42,\"ok\":false,\"reason\":\"unavailable\"}", AppCommandOutcome.Unavailable)]
    [InlineData("{\"t\":\"command_result\",\"id\":42,\"ok\":false,\"reason\":\"error\"}", AppCommandOutcome.Failed)]
    public void ReadsValidatedCommandResult(string line, AppCommandOutcome expected)
    {
        Assert.True(FusionBridge.TryReadCommandResult(line, out var id, out var actual));
        Assert.Equal(42, id);
        Assert.Equal(expected, actual);
    }

    [Theory]
    [InlineData("{\"t\":\"command_result\",\"id\":0,\"ok\":true,\"reason\":\"started\"}")]
    [InlineData("{\"t\":\"command_result\",\"id\":\"42\",\"ok\":true,\"reason\":\"started\"}")]
    [InlineData("{\"t\":\"command_result\",\"id\":42,\"ok\":true,\"reason\":\"error\"}")]
    [InlineData("{\"t\":\"command_result\",\"id\":42,\"ok\":false,\"reason\":\"started\"}")]
    [InlineData("{\"t\":\"command_result\",\"id\":42,\"ok\":\"yes\",\"reason\":\"started\"}")]
    [InlineData("{\"t\":\"context\",\"id\":42,\"ok\":true,\"reason\":\"started\"}")]
    [InlineData("not-json")]
    public void RejectsMalformedCommandResult(string line) =>
        Assert.False(FusionBridge.TryReadCommandResult(line, out _, out _));

    [Fact]
    public async Task CommandAcknowledgmentsMatchIdsAndDisconnectUnconfirmsPendingCommand()
    {
        await using var bridge = new FusionBridge(0);
        await bridge.StartAsync(CancellationToken.None);
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, bridge.ListeningPort);
        var stream = client.GetStream();
        using var reader = new StreamReader(stream, new UTF8Encoding(false), leaveOpen: true);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true)
            { AutoFlush = true };
        await writer.WriteLineAsync("{\"t\":\"hello\",\"app\":\"openspmouse-fusion\"}");
        Assert.NotNull(await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(2)));
        await WaitForConnectionAsync(bridge);

        var accepted = bridge.SendCommandAsync("tool:extrude");
        var firstId = await ReadCommandIdAsync(reader, "tool", "extrude");
        await writer.WriteLineAsync($"{{\"t\":\"command_result\",\"id\":{firstId + 1},\"ok\":true,\"reason\":\"started\"}}");
        Assert.False(accepted.IsCompleted);
        await writer.WriteLineAsync($"{{\"t\":\"command_result\",\"id\":{firstId},\"ok\":true,\"reason\":\"started\"}}");
        Assert.Equal(AppCommandOutcome.Accepted, await accepted.WaitAsync(TimeSpan.FromSeconds(2)));

        var unavailable = bridge.SendCommandAsync("view:top");
        var secondId = await ReadCommandIdAsync(reader, "view", "top");
        Assert.True(secondId > firstId);
        await writer.WriteLineAsync($"{{\"t\":\"command_result\",\"id\":{secondId},\"ok\":false,\"reason\":\"unavailable\"}}");
        Assert.Equal(AppCommandOutcome.Unavailable, await unavailable.WaitAsync(TimeSpan.FromSeconds(2)));

        var disconnected = bridge.SendCommandAsync("view:fit");
        await ReadCommandIdAsync(reader, "view", "fit");
        client.Close();
        Assert.Equal(AppCommandOutcome.Unconfirmed, await disconnected.WaitAsync(TimeSpan.FromSeconds(2)));
    }

    [Fact]
    public async Task CommandWithoutAcknowledgmentTimesOutAsUnconfirmed()
    {
        await using var bridge = new FusionBridge(0, TimeSpan.FromMilliseconds(100));
        await bridge.StartAsync(CancellationToken.None);
        using var client = new TcpClient();
        await client.ConnectAsync(IPAddress.Loopback, bridge.ListeningPort);
        var stream = client.GetStream();
        using var reader = new StreamReader(stream, new UTF8Encoding(false), leaveOpen: true);
        await using var writer = new StreamWriter(stream, new UTF8Encoding(false), leaveOpen: true)
            { AutoFlush = true };
        await writer.WriteLineAsync("{\"t\":\"hello\",\"app\":\"openspmouse-fusion\"}");
        Assert.NotNull(await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(2)));
        await WaitForConnectionAsync(bridge);

        var command = bridge.SendCommandAsync("view:fit");
        await ReadCommandIdAsync(reader, "view", "fit");
        Assert.Equal(AppCommandOutcome.Unconfirmed, await command.WaitAsync(TimeSpan.FromSeconds(2)));
    }

    private static async Task WaitForConnectionAsync(FusionBridge bridge)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
        while (!bridge.IsConnected)
            await Task.Delay(10, timeout.Token);
    }

    private static async Task<long> ReadCommandIdAsync(StreamReader reader, string type, string name)
    {
        var line = await reader.ReadLineAsync().WaitAsync(TimeSpan.FromSeconds(2));
        Assert.NotNull(line);
        using var json = JsonDocument.Parse(line);
        Assert.Equal(type, json.RootElement.GetProperty("t").GetString());
        Assert.Equal(name, json.RootElement.GetProperty("name").GetString());
        return json.RootElement.GetProperty("id").GetInt64();
    }
}
