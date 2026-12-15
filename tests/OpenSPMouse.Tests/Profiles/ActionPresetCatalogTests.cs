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
        Assert.Equal(47, presets.Count(preset => preset.Value.StartsWith("tool:", StringComparison.Ordinal)));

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
    public void RestoringIconUsesBundledStarterRatherThanEditedProfile()
    {
        var fusion = new ProfileDocument().ForExecutable("Fusion360.exe");
        fusion.Contexts.Single(context => context.Id == "fusion.sketch")
            .GetOrCreateButton(13).ShortIconPath = @"C:\Images\my-icon.png";

        Assert.Equal("builtin:fusion-sketch-line", StarterIconCatalog.ForButton(fusion, "fusion.sketch", 13, held: false));
        Assert.Null(StarterIconCatalog.ForButton(fusion, "fusion.sketch", 13, held: true));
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
