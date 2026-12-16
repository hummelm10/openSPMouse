using OpenSPMouse.App;
using OpenSPMouse.Core;

namespace OpenSPMouse.Tests.Display;

public sealed class AppletMotionTests
{
    [Fact]
    public void MeaningfulRawCapMotionCanReturnFromAppletEvenWhenAxesAreDisabled()
    {
        Assert.False(MainWindow.IsMeaningfulAppletMotion(
            new MotionFrame(0.02, 0, 0, 0, 0, 0), 0.04));
        Assert.True(MainWindow.IsMeaningfulAppletMotion(
            new MotionFrame(0.12, 0, 0, 0, 0, 0), 0.04));
        Assert.False(MainWindow.IsMeaningfulAppletMotion(
            new MotionFrame(0.12, 0, 0, 0, 0, 0), 0.20));
    }
}
