using OpenSPMouse.App.Hardware;

namespace OpenSPMouse.Tests.Hardware;

public sealed class LcdPixelDimmingTests
{
    [Fact]
    public void FullBrightnessPreservesRgb565Pixels()
    {
        byte[] source = [0x00, 0xF8, 0xE0, 0x07, 0x1F, 0x00, 0xFF, 0xFF];
        Assert.Equal(source, LcdPixelDimming.Scale(source, 100));
    }

    [Fact]
    public void ZeroBrightnessClearsEveryPixel()
    {
        byte[] source = [0x00, 0xF8, 0xE0, 0x07, 0x1F, 0x00, 0xFF, 0xFF];
        Assert.Equal(new byte[source.Length], LcdPixelDimming.Scale(source, 0));
    }

    [Fact]
    public void IntermediateBrightnessScalesColorChannelsIndependently()
    {
        byte[] redGreenBlueWhite = [0x00, 0xF8, 0xE0, 0x07, 0x1F, 0x00, 0xFF, 0xFF];
        // 50% turns maximum red and blue (31) into 16 and green (63) into 32.
        Assert.Equal([0x00, 0x80, 0x00, 0x04, 0x10, 0x00, 0x10, 0x84],
            LcdPixelDimming.Scale(redGreenBlueWhite, 50));
    }
}
