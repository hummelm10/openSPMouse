using OpenSPMouse.App.Integrations;
using OpenSPMouse.Core;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Integrations;

public class MitCadNavigationModeTests
{
    private static readonly MotionFrame Motion = new(0.1, 0.2, 0.3, 0.4, 0.5, 0.6);

    [Fact]
    public void NativeDeviceModeSuppressesAllOpenSPMouseMotion()
    {
        Assert.Equal(MotionFrame.Zero,
            IntegrationManager.MitCadMotion(MitCadNavigationMode.NativeDevice, Motion));
    }

    [Fact]
    public void McpModePreservesAllSixAxesForMitCadMapping()
    {
        var forwarded = IntegrationManager.MitCadMotion(MitCadNavigationMode.OpenSPMouseBridge, Motion);
        Assert.Equal(Motion, forwarded);
        Assert.Equal(new[] { 0.1, -0.3, 0.2, 0.4, -0.6, 0.5 },
            MitCadAxisMapping.ToViewAxes(forwarded));
    }
}
