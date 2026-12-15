using OpenSPMouse.App.Integrations;

namespace OpenSPMouse.Tests.Integrations;

public sealed class FusionContextStatusTests
{
    [Theory]
    [InlineData("fusion.tab.pcb3dtab", "3D PCB")]
    [InlineData("fusion.tab.package3dtab", "Package")]
    [InlineData("fusion.tab.editsnapshottab", "Position")]
    [InlineData("fusion.sketch", "Sketch")]
    [InlineData("fusion.design", "Design")]
    public void StatusUsesTheActiveFusionPage(string context, string expected)
    {
        Assert.Equal(expected, IntegrationManager.FusionContextName(context));
    }
}
