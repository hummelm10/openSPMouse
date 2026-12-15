using OpenSPMouse.App.Integrations;
using OpenSPMouse.Core;

namespace OpenSPMouse.Tests.Integrations;

public class MitCadAxisMappingTests
{
    [Fact]
    public void RotatesTranslationAndRotationFromDeviceToViewportBasis()
    {
        var raw = new MotionFrame(0.1, 0.2, 0.3, 0.4, 0.5, 0.6);

        Assert.Equal(new[] { 0.1, -0.3, 0.2, 0.4, -0.6, 0.5 },
            MitCadAxisMapping.ToViewAxes(raw));
    }
}
