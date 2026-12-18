using System.Text.Json;
using OpenSPMouse.App.Integrations;
using OpenSPMouse.Core;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Integrations;

public sealed class OnshapeKeyboardMotionTests
{
    [Fact]
    public void StarterIsOffAndCannotBeEnabledForAnotherWebsite()
    {
        var document = new ProfileDocument();
        var onshape = document.ForForegroundTarget("chrome.exe", OnshapeDefaults.Origin);
        Assert.False(onshape.OnshapeKeyboardMotionEnabled);
        onshape.OnshapeKeyboardMotionEnabled = true;
        document.Validate();
        var saved = JsonSerializer.Deserialize<ProfileDocument>(
            JsonSerializer.Serialize(document))!;
        Assert.True(saved.ForForegroundTarget("chrome.exe", OnshapeDefaults.Origin)
            .OnshapeKeyboardMotionEnabled);

        document.GlobalProfile.OnshapeKeyboardMotionEnabled = true;
        Assert.Throws<InvalidDataException>(document.Validate);
    }

    [Theory]
    [InlineData(0.7, 0, 0, 0, 0, 0, "Ctrl+Shift+Right")]
    [InlineData(0, 0, 0.7, 0, 0, 0, "Ctrl+Shift+Down")]
    [InlineData(0, 0.7, 0, 0, 0, 0, "Shift+Z")]
    [InlineData(0, 0, 0, 0.7, 0, 0, "Ctrl+Up")]
    [InlineData(0, 0, 0, 0, 0, 0.7, "Ctrl+Left")]
    [InlineData(0, 0, 0, 0, 0.7, 0, null)]
    public void UsesDocumentedKeyboardStepsAndNeverMapsRoll(
        double tx, double ty, double tz, double rx, double ry, double rz,
        string? expected)
    {
        var nav = new OnshapeKeyboardMotion();
        Assert.Equal(expected, nav.NextChord(new MotionFrame(tx, ty, tz, rx, ry, rz),
            true, TimeSpan.Zero));
    }

    [Fact]
    public void OnlyOneAxisPulsesAtABoundedRateAndFocusLossResetsImmediately()
    {
        var nav = new OnshapeKeyboardMotion();
        var mixed = new MotionFrame(0.8, 0, 0, 0, 0, 0.6);
        Assert.Equal("Ctrl+Shift+Right", nav.NextChord(mixed, true, TimeSpan.Zero));
        Assert.Null(nav.NextChord(mixed, true, TimeSpan.FromMilliseconds(20)));
        Assert.Equal("Ctrl+Shift+Right", nav.NextChord(mixed, true,
            TimeSpan.FromMilliseconds(120)));
        Assert.Null(nav.NextChord(mixed, false, TimeSpan.FromMilliseconds(130)));
        Assert.Equal("Ctrl+Shift+Right", nav.NextChord(mixed, true,
            TimeSpan.FromMilliseconds(131)));
        Assert.Null(nav.NextChord(MotionFrame.Zero, true,
            TimeSpan.FromMilliseconds(140)));
        Assert.Equal("Ctrl+Shift+Right", nav.NextChord(mixed, true,
            TimeSpan.FromMilliseconds(141)));
    }

    [Fact]
    public void TinyDeflectionAndUnknownFocusProduceNoKeyboardAction()
    {
        var nav = new OnshapeKeyboardMotion();
        Assert.Null(nav.NextChord(new MotionFrame(0.17, 0, 0, 0, 0, 0), true,
            TimeSpan.Zero));
        Assert.Null(nav.NextChord(new MotionFrame(1, 0, 0, 0, 0, 0), false,
            TimeSpan.FromSeconds(1)));
    }

    [Fact]
    public void DominantRawRollSuppressesCoupledPanUntilAnotherAxisClearlyWins()
    {
        var nav = new OnshapeKeyboardMotion();
        var coupledPan = new MotionFrame(0.35, 0, 0, 0, 0, 0);
        Assert.Null(nav.NextChord(coupledPan, true, TimeSpan.Zero,
            new MotionFrame(0.35, 0, 0, 0, 0.65, 0)));
        Assert.True(nav.NextChord(coupledPan, true, TimeSpan.FromMilliseconds(100),
            new MotionFrame(0.35, 0, 0, 0, 0.30, 0)) is null,
            "roll hysteresis should not leak a pan pulse near the crossover");
        Assert.Equal("Ctrl+Shift+Right", nav.NextChord(coupledPan, true,
            TimeSpan.FromMilliseconds(110),
            new MotionFrame(0.6, 0, 0, 0, 0.18, 0)));
        Assert.Null(nav.NextChord(coupledPan, false, TimeSpan.FromMilliseconds(120)));
        Assert.Null(nav.NextChord(coupledPan, true, TimeSpan.FromMilliseconds(121),
            new MotionFrame(0.35, 0, 0, 0, 0.65, 0)));
    }
}
