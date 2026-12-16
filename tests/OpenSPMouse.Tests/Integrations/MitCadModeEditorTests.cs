using OpenSPMouse.App;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Integrations;

public sealed class MitCadModeEditorTests
{
    [Fact]
    public void GlobalShowsFallbackOnlyUntilNamedMitCadProfileExists()
    {
        var global = ProfileDefinition.CreateGlobal();
        var other = new ProfileDefinition { Name = "Other", Executable = "Other.exe" };
        var profiles = new List<ProfileDefinition> { global, other };

        Assert.True(MainWindow.ShouldShowMitCadModeEditor(global, profiles));
        Assert.False(MainWindow.ShouldShowMitCadModeEditor(other, profiles));

        var mitCad = new ProfileDefinition
            { Name = "My MitCad", Executable = @"C:\Apps\MITCAD.exe" };
        profiles.Add(mitCad);

        Assert.False(MainWindow.ShouldShowMitCadModeEditor(global, profiles));
        Assert.True(MainWindow.ShouldShowMitCadModeEditor(mitCad, profiles));
    }
}
