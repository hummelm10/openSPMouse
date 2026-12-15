using OpenSPMouse.App;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Profiles;

public class LcdDisplaySourceSelectorTests
{
    [Fact]
    public void EditorUsesSelectedFusionPageEvenAfterLiveStateResetsToGlobal()
    {
        var profiles = new ProfileDocument();
        var fusion = profiles.ForExecutable("Fusion360.exe");

        var source = LcdDisplaySourceSelector.Select(true, fusion, "fusion.tab.surfacetab",
            profiles.GlobalProfile, "");

        Assert.Same(fusion, source.Profile);
        Assert.Equal("fusion.tab.surfacetab", source.ContextId);
        Assert.True(source.IsEditorPreview);
    }

    [Fact]
    public void LeavingEditorRestoresLiveForegroundPage()
    {
        var profiles = new ProfileDocument();
        var fusion = profiles.ForExecutable("Fusion360.exe");

        var source = LcdDisplaySourceSelector.Select(false, profiles.GlobalProfile, "",
            fusion, "fusion.sketch");

        Assert.Same(fusion, source.Profile);
        Assert.Equal("fusion.sketch", source.ContextId);
        Assert.False(source.IsEditorPreview);
    }
}
