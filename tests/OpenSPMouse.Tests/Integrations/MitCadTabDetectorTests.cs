using OpenSPMouse.App.Integrations;

namespace OpenSPMouse.Tests.Integrations;

public sealed class MitCadTabDetectorTests
{
    [Theory]
    [InlineData("Solid", "mitcad.tab.solid")]
    [InlineData("Surface", "mitcad.tab.surface")]
    [InlineData("Sheet Parts", "mitcad.tab.sheetparts")]
    [InlineData("Assembly", "mitcad.tab.assembly")]
    [InlineData("Build", "mitcad.tab.build")]
    [InlineData("Manage", "mitcad.tab.manage")]
    public void SelectedDesignTabMapsToContext(string tabName, string context)
    {
        var selection = MitCadTabDetector.FromTabs(
            [("Solid", false), (tabName, true)]);
        Assert.True(selection.HasSelectedTab);
        Assert.Equal(context, selection.Context);
    }

    [Fact]
    public void UnselectedOrAmbiguousTabsLeaveTheLastContextUntouched()
    {
        Assert.False(MitCadTabDetector.FromTabs(
            [("Solid", false), ("Surface", false)]).HasSelectedTab);
        Assert.False(MitCadTabDetector.FromTabs(
            [("Solid", true), ("Surface", true)]).HasSelectedTab);
        Assert.False(MitCadTabDetector.FromTabs(
            [("Sketch", true)]).HasSelectedTab);
    }

    [Fact]
    public void SelectedNonDesignTabClearsTheLastDesignContext()
    {
        var selection = MitCadTabDetector.FromTabs([("3D Print", true)]);
        Assert.True(selection.HasSelectedTab);
        Assert.Equal(string.Empty, selection.Context);
    }
}
