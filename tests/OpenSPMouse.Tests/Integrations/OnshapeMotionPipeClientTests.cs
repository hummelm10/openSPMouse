using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using OpenSPMouse.App.Integrations;
using OpenSPMouse.Core;

namespace OpenSPMouse.Tests.Integrations;

public sealed class OnshapeMotionPipeClientTests
{
    [Fact]
    public void V1CodecWritesOnlyAllowedTargetFieldsAndBoundsAxes()
    {
        var session = Guid.Parse("e524aa22-3da7-443e-b4eb-eab5f3ab9c63");
        var target = Target(new MotionFrame(.2, -.4, .6, -.8, 1, -1));
        using var active = JsonDocument.Parse(OnshapeMotionIpcCodec.Active(session, 7, target));
        var root = active.RootElement;
        Assert.Equal(1, root.GetProperty("version").GetInt32());
        Assert.Equal(session.ToString("D"), root.GetProperty("session").GetString());
        Assert.Equal(7, root.GetProperty("sequence").GetInt64());
        Assert.True(root.GetProperty("active").GetBoolean());
        Assert.Equal("https://cad.onshape.com", root.GetProperty("origin").GetString());
        Assert.Equal("part-studio", root.GetProperty("page").GetString());
        Assert.Equal("chrome.exe", root.GetProperty("browser").GetString());
        Assert.Equal(123, root.GetProperty("foregroundWindow").GetInt64());
        Assert.Equal(-1, root.GetProperty("motion").GetProperty("rz").GetDouble());

        using var inactive = JsonDocument.Parse(OnshapeMotionIpcCodec.Inactive(session, 8));
        Assert.Equal(4, inactive.RootElement.EnumerateObject().Count());
        Assert.False(inactive.RootElement.GetProperty("active").GetBoolean());
        Assert.False(inactive.RootElement.TryGetProperty("origin", out _));
        Assert.False(inactive.RootElement.TryGetProperty("motion", out _));

        Assert.Throws<ArgumentException>(() => OnshapeMotionIpcCodec.Active(session, 9,
            target with { Page = "drawing" }));
        Assert.Throws<ArgumentException>(() => OnshapeMotionIpcCodec.Active(session, 9,
            target with { Motion = target.Motion with { Tx = double.NaN } }));
        Assert.Throws<ArgumentException>(() => OnshapeMotionIpcCodec.Active(session, 9,
            target with { Motion = target.Motion with { Tx = 1.1 } }));
    }

    [Fact]
    public async Task PipeSendsActiveThenExplicitRevocation()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var name = TestPipeName();
        await using var server = Server(name);
        await using var sender = new OnshapeMotionPipeClient(name);
        sender.Publish(Target(new MotionFrame(.5, 0, 0, 0, 0, 0)));
        await server.WaitForConnectionAsync(timeout.Token);
        using var reader = Reader(server);
        var active = await ReadUntilAsync(reader, true, timeout.Token);
        Assert.Equal(.5, active.GetProperty("motion").GetProperty("tx").GetDouble());

        sender.Revoke();
        var inactive = await ReadUntilAsync(reader, false, timeout.Token);
        Assert.True(inactive.GetProperty("sequence").GetInt64() >
            active.GetProperty("sequence").GetInt64());
        Assert.False(inactive.TryGetProperty("motion", out _));

    }

    [Fact]
    public async Task SingleFrameExpiresToInactiveWhenInputStops()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var name = TestPipeName();
        await using var server = Server(name);
        await using var sender = new OnshapeMotionPipeClient(name);
        sender.Publish(Target(new MotionFrame(0, .6, 0, 0, 0, 0)));
        await server.WaitForConnectionAsync(timeout.Token);
        using var reader = Reader(server);
        _ = await ReadUntilAsync(reader, true, timeout.Token);
        _ = await ReadUntilAsync(reader, false, timeout.Token);
    }

    [Fact]
    public async Task ReconnectKeepsSessionAndIncreasingSequence()
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5));
        var name = TestPipeName();
        await using var sender = new OnshapeMotionPipeClient(name);
        Guid session;
        long sequence;
        await using (var firstServer = Server(name))
        {
            sender.Publish(Target(new MotionFrame(.3, 0, 0, 0, 0, 0)));
            await firstServer.WaitForConnectionAsync(timeout.Token);
            using var firstReader = Reader(firstServer);
            var first = await ReadUntilAsync(firstReader, true, timeout.Token);
            session = first.GetProperty("session").GetGuid();
            sequence = first.GetProperty("sequence").GetInt64();
        }

        await using var secondServer = Server(name);
        sender.Publish(Target(new MotionFrame(0, 0, 0, .4, 0, 0)));
        await secondServer.WaitForConnectionAsync(timeout.Token);
        using var secondReader = Reader(secondServer);
        var second = await ReadUntilAsync(secondReader, true, timeout.Token);
        Assert.Equal(session, second.GetProperty("session").GetGuid());
        Assert.True(second.GetProperty("sequence").GetInt64() > sequence);
        Assert.Equal(.4, second.GetProperty("motion").GetProperty("rx").GetDouble());
    }

    private static OnshapeMotionTarget Target(MotionFrame motion) =>
        new("part-studio", "chrome.exe", 123, motion);

    private static string TestPipeName() =>
        "OpenSPMouse.Onshape.Test." + Guid.NewGuid().ToString("N");

    private static NamedPipeServerStream Server(string name) =>
        new(name, PipeDirection.In, 1, PipeTransmissionMode.Byte,
            PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);

    private static StreamReader Reader(Stream stream) =>
        new(stream, new UTF8Encoding(false, true), false, 4096, leaveOpen: true);

    private static async Task<JsonElement> ReadUntilAsync(StreamReader reader,
        bool active, CancellationToken token)
    {
        while (true)
        {
            var line = await reader.ReadLineAsync(token);
            Assert.NotNull(line);
            Assert.True(Encoding.UTF8.GetByteCount(line) <= 4096);
            using var parsed = JsonDocument.Parse(line);
            var root = parsed.RootElement;
            if (root.GetProperty("active").GetBoolean() == active) return root.Clone();
        }
    }
}
