using OpenSPMouse.App;
using OpenSPMouse.App.Hardware;

namespace OpenSPMouse.Tests.Display;

public sealed class LcdPictureTransitionTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void EndpointsAreTheExactSourceFrames(int kindValue)
    {
        var oldFrame = Filled(0xf800);
        var newFrame = Filled(0x07e0);
        var kind = (LcdPictureTransitionKind)kindValue;

        Assert.Equal(oldFrame, LcdPictureTransition.Blend(oldFrame, newFrame, kind, 0));
        Assert.Equal(newFrame, LcdPictureTransition.Blend(oldFrame, newFrame, kind, 1));
    }

    [Fact]
    public void FadeInterpolatesRgbChannelsWithoutChangingFrameSize()
    {
        var oldFrame = Filled(0xf800);
        var newFrame = Filled(0x07e0);

        var middle = LcdPictureTransition.Blend(oldFrame, newFrame,
            LcdPictureTransitionKind.Fade, 0.5);

        Assert.Equal(SpacePilotProDisplay.Rgb565Bytes, middle.Length);
        Assert.All(Enumerable.Range(0, middle.Length / 2), index =>
            Assert.Equal((ushort)0x8400, Pixel(middle, index)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void WipeRevealsHalfTheColumnsInEitherDirection(int seed)
    {
        var oldFrame = Filled(0xf800);
        var newFrame = Filled(0x07e0);

        var middle = LcdPictureTransition.Blend(oldFrame, newFrame,
            LcdPictureTransitionKind.Wipe, 0.5, seed);

        for (var x = 0; x < SpacePilotProDisplay.Width; x++)
        {
            var expected = seed == 0
                ? (x < SpacePilotProDisplay.Width / 2 ? 0x07e0 : 0xf800)
                : (x >= SpacePilotProDisplay.Width / 2 ? 0x07e0 : 0xf800);
            Assert.Equal((ushort)expected, Pixel(middle, x));
            Assert.Equal((ushort)expected, Pixel(middle,
                (SpacePilotProDisplay.Height - 1) * SpacePilotProDisplay.Width + x));
        }
    }

    [Fact]
    public void DissolvePatternIsStableAndOnlyRevealsMoreNewPixels()
    {
        var oldFrame = Filled(0xf800);
        var newFrame = Filled(0x07e0);

        var early = LcdPictureTransition.Blend(oldFrame, newFrame,
            LcdPictureTransitionKind.Dissolve, 0.25, seed: 42);
        var late = LcdPictureTransition.Blend(oldFrame, newFrame,
            LcdPictureTransitionKind.Dissolve, 0.75, seed: 42);
        var repeat = LcdPictureTransition.Blend(oldFrame, newFrame,
            LcdPictureTransitionKind.Dissolve, 0.25, seed: 42);

        Assert.Equal(early, repeat);
        var earlyNew = 0;
        var lateNew = 0;
        for (var i = 0; i < early.Length / 2; i++)
        {
            var first = Pixel(early, i);
            var second = Pixel(late, i);
            if (first == 0x07e0) earlyNew++;
            if (second == 0x07e0) lateNew++;
            if (first == 0x07e0) Assert.Equal((ushort)0x07e0, second);
        }
        Assert.InRange(earlyNew, 0.20 * early.Length / 2, 0.30 * early.Length / 2);
        Assert.InRange(lateNew, 0.70 * late.Length / 2, 0.80 * late.Length / 2);
    }

    [Fact]
    public void RandomChoiceCanReachAllThreeTransitionKinds()
    {
        var random = new Random(1234);
        var kinds = Enumerable.Range(0, 100)
            .Select(_ => LcdPictureTransition.PickRandom(random)).ToHashSet();
        Assert.Equal(3, kinds.Count);
    }

    [Fact]
    public void RejectsMalformedFramesAndProgress()
    {
        var frame = Filled(0x0000);
        Assert.Throws<ArgumentException>(() => LcdPictureTransition.Blend(
            new byte[1], frame, LcdPictureTransitionKind.Fade, 0.5));
        Assert.Throws<ArgumentOutOfRangeException>(() => LcdPictureTransition.Blend(
            frame, frame, LcdPictureTransitionKind.Fade, double.NaN));
    }

    private static byte[] Filled(ushort color)
    {
        var frame = new byte[SpacePilotProDisplay.Rgb565Bytes];
        for (var i = 0; i < frame.Length; i += 2)
        {
            frame[i] = (byte)color;
            frame[i + 1] = (byte)(color >> 8);
        }
        return frame;
    }

    private static ushort Pixel(byte[] frame, int index) =>
        (ushort)(frame[index * 2] | frame[index * 2 + 1] << 8);
}
