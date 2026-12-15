using OpenSPMouse.App.Hardware;
using OpenSPMouse.Core;
using System.Reflection;

namespace OpenSPMouse.Tests.Hardware;

public sealed class SpacePilotProProtocolTests
{
    [Fact]
    public void TranslationAndRotationReportsPreserveTheOtherThreeAxes()
    {
        var parser = new SpacePilotProReportParser();
        var buttons = new List<ButtonEvent>();

        Assert.True(parser.Apply([1, 0x5E, 0x01, 0xA2, 0xFE, 0, 0], buttons));
        Assert.Equal(1, parser.CurrentMotion.Tx);
        Assert.Equal(-1, parser.CurrentMotion.Ty);
        Assert.Equal(0, parser.CurrentMotion.Tz);

        Assert.True(parser.Apply([2, 0, 0, 0xAF, 0x00, 0, 0], buttons));
        Assert.Equal(1, parser.CurrentMotion.Tx);
        Assert.Equal(-1, parser.CurrentMotion.Ty);
        Assert.Equal(0.5, parser.CurrentMotion.Ry);
    }

    [Fact]
    public void ButtonReportsEmitOnlyChangedEdgesAndResetReleasesHeldKeys()
    {
        var parser = new SpacePilotProReportParser();
        var edges = new List<ButtonEvent>();

        Assert.False(parser.Apply([3, 0x01, 0x10, 0, 0], edges));
        Assert.Equal([new ButtonEvent(1, true), new ButtonEvent(13, true)], edges);

        parser.Apply([3, 0x01, 0x10, 0, 0], edges);
        Assert.Empty(edges);

        Assert.Equal([new ButtonEvent(1, false), new ButtonEvent(13, false)], parser.Reset());
        Assert.Equal(MotionFrame.Zero, parser.CurrentMotion);
    }

    [Fact]
    public void InvalidOrUnrelatedReportsDoNotChangeState()
    {
        var parser = new SpacePilotProReportParser();
        var edges = new List<ButtonEvent>();
        Assert.False(parser.Apply([1, 0], edges));
        Assert.False(parser.Apply([99, 1, 2, 3], edges));
        Assert.Equal(MotionFrame.Zero, parser.CurrentMotion);
        Assert.Empty(edges);
    }

    [Fact]
    public void LcdTransferHasHeaderAndTransposesLandscapePixels()
    {
        byte[] image = new byte[SpacePilotProDisplay.Rgb565Bytes];
        // Distinct corners reveal panel rotation or mirroring mistakes.
        SetPixel(image, 0, 0, 0x1234);
        SetPixel(image, 319, 0, 0x4567);
        SetPixel(image, 0, 239, 0x89AB);
        SetPixel(image, 319, 239, 0xCDEF);

        byte[] transfer = SpacePilotProDisplay.BuildTransfer(image);
        Assert.Equal(SpacePilotProDisplay.TransferBytes, transfer.Length);
        Assert.Equal(0x10, transfer[0]);
        Assert.Equal(0x0F, transfer[1]);
        Assert.Equal(0x0F, transfer[15]);
        Assert.Equal(0x00, transfer[256]);
        Assert.Equal(0x34, transfer[512]);
        Assert.Equal(0x12, transfer[513]);
        Assert.Equal(0x4567, GetPanelPixel(transfer, 0, 319));
        Assert.Equal(0x89AB, GetPanelPixel(transfer, 239, 0));
        Assert.Equal(0xCDEF, GetPanelPixel(transfer, 239, 319));
    }

    [Fact]
    public void BrightnessPacketPlacesLevelInNineByteDataStage()
    {
        Assert.Equal([0x00, 0xE2, 0x12, 0x00, 0x8C, 0x11, 0x00, 0x10, 0x00],
            SpacePilotProDisplay.BuildBrightnessPayload(0));
        Assert.Equal(75, SpacePilotProDisplay.BuildBrightnessPayload(75)[0]);
        Assert.Throws<ArgumentOutOfRangeException>(() => SpacePilotProDisplay.BuildBrightnessPayload(101));
    }

    [Fact]
    public void DisconnectNotifiesBeforeSyntheticButtonRelease()
    {
        using var input = new SpacePilotProInput();
        var events = new List<string>();
        input.ConnectionChanged += connected => events.Add(connected ? "connected" : "disconnected");
        input.ButtonChanged += edge => events.Add($"key {edge.Key} {(edge.Down ? "down" : "up")}");

        var type = typeof(SpacePilotProInput);
        var parser = (SpacePilotProReportParser)type.GetField("_parser", BindingFlags.Instance | BindingFlags.NonPublic)!
            .GetValue(input)!;
        parser.Apply([3, 0x01], new List<ButtonEvent>());
        type.GetField("_deviceHandle", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(input, new IntPtr(42));
        type.GetMethod("SetDevice", BindingFlags.Instance | BindingFlags.NonPublic)!
            .Invoke(input, [IntPtr.Zero]);

        Assert.Equal(["disconnected", "key 1 up"], events);
    }

    private static void SetPixel(byte[] image, int x, int y, ushort value)
    {
        int offset = (y * SpacePilotProDisplay.Width + x) * 2;
        image[offset] = (byte)value;
        image[offset + 1] = (byte)(value >> 8);
    }

    private static ushort GetPanelPixel(byte[] transfer, int x, int y)
    {
        int offset = 512 + (y * SpacePilotProDisplay.Height + x) * 2;
        return (ushort)(transfer[offset] | transfer[offset + 1] << 8);
    }
}
