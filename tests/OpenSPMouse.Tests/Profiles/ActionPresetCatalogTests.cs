using OpenSPMouse.App;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Profiles;

public class ActionPresetCatalogTests
{
    [Fact]
    public void OnshapePickerNamesDocumentShortcutsAndRestoresStarterIcon()
    {
        var profile = new ProfileDocument().ForForegroundTarget(
            "chrome.exe", OnshapeDefaults.Origin);
        var presets = ActionPresetCatalog.ForProfile(profile, null);
        var sketch = ActionPresetCatalog.Match(presets, ButtonActionKind.Shortcut,
            "Shift+S");
        Assert.Equal("Onshape · Part Studio · Create Sketch", sketch.Label);
        Assert.Equal("builtin:fusion-tool-create-sketch", sketch.SuggestedIcon);
        Assert.DoesNotContain(presets, preset =>
            preset.Kind == ButtonActionKind.AppCommand && preset.Value == "iso");

        profile.GetOrCreateButton(17).ShortIconPath = @"C:\Images\search.png";
        Assert.Equal("builtin:onshape-search",
            StarterIconCatalog.ForButton(profile, null, 17, held: false));
    }

    [Fact]
    public void OnshapePickerUsesTheSelectedPagesMeaningForSharedShortcuts()
    {
        var profile = new ProfileDocument().ForForegroundTarget(
            "chrome.exe", OnshapeDefaults.Origin);
        var assembly = ActionPresetCatalog.ForProfile(profile, OnshapeDefaults.AssemblyContextId);
        var snap = ActionPresetCatalog.Match(assembly, ButtonActionKind.Shortcut,
            "Shift+S");
        Assert.Equal("Onshape · Assembly · Snap mode", snap.Label);
        Assert.Equal("builtin:fusion-tool-align", snap.SuggestedIcon);

        var drawing = ActionPresetCatalog.ForProfile(profile, OnshapeDefaults.DrawingContextId);
        var note = ActionPresetCatalog.Match(drawing, ButtonActionKind.Shortcut, "N");
        Assert.Equal("Onshape · Drawing · Note", note.Label);
        Assert.Equal("builtin:solidcraft-tab-note-add", note.SuggestedIcon);
        Assert.Equal("builtin:fusion-sketch-dimension",
            StarterIconCatalog.ForButton(profile, OnshapeDefaults.DrawingContextId,
                14, held: false));
    }

    [Fact]
    public void FusionPickerNamesStoredViewAndToolCommands()
    {
        var fusion = new ProfileDocument().ForExecutable("Fusion360.exe");
        var presets = ActionPresetCatalog.ForProfile(fusion, "fusion.tab.solid");

        var isometric = ActionPresetCatalog.Match(presets, ButtonActionKind.AppCommand, "iso");
        Assert.Equal("View · Isometric view", isometric.Label);
        Assert.Equal("Isometric", isometric.SuggestedLabel);

        var extrude = ActionPresetCatalog.Match(presets, ButtonActionKind.AppCommand, "tool:extrude");
        Assert.Equal("Fusion · Solid · Extrude", extrude.Label);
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
            Assert.StartsWith("Fusion · ", choice.Label);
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
        Assert.Equal("Fusion · Solid · Custom tool", custom.Label);
        Assert.Equal("tool:custom", custom.Value);
        Assert.Equal("builtin:fusion-tool-custom", custom.SuggestedIcon);
    }

    [Fact]
    public void PageQualifiedLabelsDistinguishSameNamedToolsAcrossIntegrations()
    {
        var document = new ProfileDocument();
        var examples = new[]
        {
            (Exe: "Fusion360.exe", Context: "fusion.tab.surface",
                First: "tool:surface-offset", Second: "tool:sketch-offset",
                FirstPage: "Surface", SecondPage: "Sketch"),
            (Exe: "mitcad.exe", Context: "mitcad.tab.surface",
                First: "surface.extrude", Second: "solid.extrude",
                FirstPage: "Surface", SecondPage: "Solid"),
            (Exe: "solidcraft.exe", Context: "solidcraft.tab.surface",
                First: "surface.revolve", Second: "solid.revolve",
                FirstPage: "Surface", SecondPage: "Model")
        };
        foreach (var example in examples)
        {
            var profile = document.ForExecutable(example.Exe);
            var presets = ActionPresetCatalog.ForProfile(profile, example.Context);
            var first = ActionPresetCatalog.Match(presets, ButtonActionKind.AppCommand,
                example.First);
            var second = ActionPresetCatalog.Match(presets, ButtonActionKind.AppCommand,
                example.Second);
            Assert.Contains(" · " + example.FirstPage + " · ", first.Label);
            Assert.Contains(" · " + example.SecondPage + " · ", second.Label);
            Assert.NotEqual(first.Label, second.Label);
            Assert.Equal(first.SuggestedLabel, second.SuggestedLabel);
        }
        var solidCraft = document.ForExecutable("solidcraft.exe");
        var surface = ActionPresetCatalog.ForProfile(solidCraft, "solidcraft.tab.surface");
        Assert.Equal("SolidCraft · Surface · Create Sketch",
            ActionPresetCatalog.Match(surface, ButtonActionKind.AppCommand,
                "sketch.create").Label);
    }
}
