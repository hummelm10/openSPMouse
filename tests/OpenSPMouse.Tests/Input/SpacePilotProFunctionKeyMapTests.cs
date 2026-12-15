using OpenSPMouse.Core;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Input;

public sealed class SpacePilotProFunctionKeyMapTests
{
    [Theory]
    [InlineData(18, 13)]
    [InlineData(19, 14)]
    [InlineData(20, 15)]
    [InlineData(21, 16)]
    [InlineData(22, 17)]
    public void SecondActionReportsResolveToFivePhysicalKeys(int reported, int physical)
    {
        Assert.True(SpacePilotProFunctionKeyMap.TryGetPhysicalKeyForHold(reported, out var mapped));
        Assert.Equal(physical, mapped);
    }

    [Theory]
    [InlineData(13)]
    [InlineData(17)]
    [InlineData(23)]
    public void OtherReportsAreNotSecondActions(int reported)
    {
        Assert.False(SpacePilotProFunctionKeyMap.TryGetPhysicalKeyForHold(reported, out var mapped));
        Assert.Equal(0, mapped);
    }

    [Fact]
    public void StockHeldToolRunsItsSeparateAction()
    {
        var document = new ProfileDocument();
        var fusion = document.ForExecutable("Fusion360.exe");

        var action = SpacePilotProFunctionKeyMap.ResolveHoldAction(document, fusion, 19,
            "fusion.design");

        Assert.Equal("tool:sweep", action?.Value);
        Assert.Equal("tool:extrude", document.ResolveButton(fusion, 14)?.ShortAction.Value);
    }

    [Fact]
    public void SketchContextChoosesItsOwnHeldActionAndDoesNotInheritDesignHold()
    {
        var document = new ProfileDocument();
        var fusion = document.ForExecutable("Fusion360.exe");

        Assert.Equal("tool:sketch-slot", SpacePilotProFunctionKeyMap.ResolveHoldAction(
            document, fusion, 19, "fusion.sketch")?.Value);

        var sketch = fusion.Contexts.Single(context => context.Id == "fusion.sketch");
        sketch.GetOrCreateButton(14).LongAction = new ButtonAction
        {
            Kind = ButtonActionKind.Shortcut, Value = "Shift+R"
        };
        var action = SpacePilotProFunctionKeyMap.ResolveHoldAction(document, fusion, 19,
            "fusion.sketch");

        Assert.Equal(ButtonActionKind.Shortcut, action?.Kind);
        Assert.Equal("Shift+R", action?.Value);
    }

    [Fact]
    public void LegacyRawKeyBindingIsPreservedWhenPhysicalKeyHasNoHeldAction()
    {
        var document = new ProfileDocument();
        var fusion = document.ForExecutable("Fusion360.exe");
        fusion.GetOrCreateButton(14).LongAction = new ButtonAction();
        fusion.Contexts.Single(context => context.Id == "fusion.sketch")
            .GetOrCreateButton(14).LongAction = new ButtonAction();
        document.GlobalProfile.GetOrCreateButton(19).ShortAction = new ButtonAction
        {
            Kind = ButtonActionKind.Shortcut, Value = "Ctrl+K"
        };

        var action = SpacePilotProFunctionKeyMap.ResolveHoldAction(document, fusion, 19,
            "fusion.sketch");

        Assert.Equal("Ctrl+K", action?.Value);
        Assert.Equal("Ctrl+K", SpacePilotProFunctionKeyMap.ResolveHoldAction(document,
            fusion, 19, "fusion.design")?.Value);
        Assert.Null(SpacePilotProFunctionKeyMap.ResolveHoldAction(document,
            fusion, 17, "fusion.design"));
    }
}
