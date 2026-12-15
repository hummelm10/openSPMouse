using OpenSPMouse.App;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Profiles;

public class ActionPresetCatalogTests
{
    [Fact]
    public void FusionPickerNamesStoredViewAndToolCommands()
    {
        var fusion = new ProfileDocument().ForExecutable("Fusion360.exe");
        var presets = ActionPresetCatalog.ForProfile(fusion, "fusion.tab.solid");

        var isometric = ActionPresetCatalog.Match(presets, ButtonActionKind.AppCommand, "iso");
        Assert.Equal("View · Isometric view", isometric.Label);
        Assert.Equal("Isometric", isometric.SuggestedLabel);

        var extrude = ActionPresetCatalog.Match(presets, ButtonActionKind.AppCommand, "tool:extrude");
        Assert.Equal("Fusion tool · Extrude", extrude.Label);
        Assert.Equal("builtin:fusion-tool-extrude", extrude.SuggestedIcon);
        Assert.True(presets.Count(preset => preset.Value.StartsWith("tool:", StringComparison.Ordinal)) >= 47);

        var starterBindings = fusion.Buttons.Concat(fusion.Contexts.SelectMany(context => context.Buttons));
        foreach (var action in starterBindings.SelectMany(binding =>
                     new[] { binding.ShortAction, binding.LongAction })
                 .Where(action => action.Kind == ButtonActionKind.AppCommand &&
                     action.Value.StartsWith("tool:", StringComparison.Ordinal)))
        {
            var choice = ActionPresetCatalog.Match(presets, action.Kind, action.Value);
            Assert.False(choice.IsCustom, "Missing friendly preset for " + action.Value);
            Assert.StartsWith("Fusion tool · ", choice.Label);
            Assert.NotNull(choice.SuggestedIcon);
        }
    }

    [Fact]
    public void SketchPickerNamesShortcutAndUnknownActionsRemainCustom()
    {
        var fusion = new ProfileDocument().ForExecutable("Fusion360.exe");
        var presets = ActionPresetCatalog.ForProfile(fusion, "fusion.sketch");

        var line = ActionPresetCatalog.Match(presets, ButtonActionKind.Shortcut, "L");
        Assert.Equal("Sketch · Line", line.Label);
        Assert.Equal("builtin:fusion-sketch-line", line.SuggestedIcon);
        Assert.True(ActionPresetCatalog.Match(presets, ButtonActionKind.AppCommand, "private-custom-id").IsCustom);
    }

    [Fact]
    public void GlobalPickerNamesBothPhysicalRotateViewCommands()
    {
        var presets = ActionPresetCatalog.ForProfile(new ProfileDocument().GlobalProfile, null);

        var clockwise = ActionPresetCatalog.Match(presets, ButtonActionKind.AppCommand, "view:roll90");
        var counterclockwise = ActionPresetCatalog.Match(presets, ButtonActionKind.AppCommand, "view:roll90-ccw");
        Assert.Equal("View · Rotate 90° clockwise", clockwise.Label);
        Assert.Equal("View · Rotate 90° counterclockwise", counterclockwise.Label);
        Assert.Equal("builtin:fusion-design-roll90", clockwise.SuggestedIcon);
        Assert.Equal("builtin:fusion-design-roll90-ccw", counterclockwise.SuggestedIcon);
        Assert.Same(clockwise, ActionPresetCatalog.Match(presets, ButtonActionKind.AppCommand, "roll90"));
        Assert.Same(counterclockwise, ActionPresetCatalog.Match(presets, ButtonActionKind.AppCommand, "roll90-ccw"));

        Assert.Equal("builtin:generic-mouse-left",
            ActionPresetCatalog.Match(presets, ButtonActionKind.MouseLeftClick, "").SuggestedIcon);
        Assert.Equal("builtin:generic-mouse-right",
            ActionPresetCatalog.Match(presets, ButtonActionKind.MouseRightClick, "").SuggestedIcon);
        Assert.Equal("builtin:generic-mouse-middle",
            ActionPresetCatalog.Match(presets, ButtonActionKind.MouseMiddleClick, "").SuggestedIcon);
        Assert.Equal("builtin:generic-wheel-up",
            ActionPresetCatalog.Match(presets, ButtonActionKind.WheelUp, "").SuggestedIcon);
        Assert.Equal("builtin:generic-wheel-down",
            ActionPresetCatalog.Match(presets, ButtonActionKind.WheelDown, "").SuggestedIcon);

        foreach (var (shortcut, icon) in new[]
        {
            ("Ctrl+Z", "generic-undo"), ("Ctrl+Y", "generic-redo"),
            ("Ctrl+C", "generic-copy"), ("Ctrl+V", "generic-paste"),
            ("Ctrl+X", "generic-cut"), ("Ctrl+S", "generic-save")
        })
        {
            var choice = ActionPresetCatalog.Match(presets, ButtonActionKind.Shortcut, shortcut);
            Assert.False(choice.IsCustom);
            Assert.Equal("builtin:" + icon, choice.SuggestedIcon);
        }
    }

    [Theory]
    [InlineData("MitCad.exe")]
    [InlineData("SolidCraft.exe")]
    public void OtherCadPickersNameInheritedRotateViewCommands(string executable)
    {
        var presets = ActionPresetCatalog.ForProfile(new ProfileDefinition { Executable = executable }, null);

        Assert.Equal("View · Rotate 90° clockwise",
            ActionPresetCatalog.Match(presets, ButtonActionKind.AppCommand, "view:roll90").Label);
        Assert.Equal("View · Rotate 90° counterclockwise",
            ActionPresetCatalog.Match(presets, ButtonActionKind.AppCommand, "view:roll90-ccw").Label);
    }

    [Fact]
    public void RestoringIconUsesBundledStarterRatherThanEditedProfile()
    {
        var fusion = new ProfileDocument().ForExecutable("Fusion360.exe");
        fusion.Contexts.Single(context => context.Id == "fusion.sketch")
            .GetOrCreateButton(13).ShortIconPath = @"C:\Images\my-icon.png";

        Assert.Equal("builtin:fusion-sketch-line", StarterIconCatalog.ForButton(fusion, "fusion.sketch", 13, held: false));
        Assert.Equal("builtin:fusion-tool-sketch-arc",
            StarterIconCatalog.ForButton(fusion, "fusion.sketch", 13, held: true));
        Assert.Null(StarterIconCatalog.ForButton(new ProfileDefinition { Executable = "OtherCad.exe" },
            null, 13, held: false));
    }

    [Fact]
    public void FutureStarterToolCommandsCanBeNamedWithoutRawEditorChanges()
    {
        var starter = new ProfileDefinition
        {
            Buttons =
            [
                new ButtonBinding
                {
                    Key = 13,
                    ShortLabel = "Custom tool",
                    ShortIconPath = "builtin:fusion-tool-custom",
                    ShortAction = new ButtonAction { Kind = ButtonActionKind.AppCommand, Value = "tool:custom" }
                }
            ]
        };
        var presets = new List<ActionPresetCatalog.Preset>();

        ActionPresetCatalog.AddFusionToolPresets(presets, starter, null);

        var custom = Assert.Single(presets);
        Assert.Equal("Fusion tool · Custom tool", custom.Label);
        Assert.Equal("tool:custom", custom.Value);
        Assert.Equal("builtin:fusion-tool-custom", custom.SuggestedIcon);
    }
}
