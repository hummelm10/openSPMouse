using OpenSPMouse.App;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Profiles;

public sealed class MitCadStarterProfileTests
{
    [Fact]
    public void NewDocumentHasEditableMitCadTapAndHoldTools()
    {
        var document = new ProfileDocument();
        var mitCad = document.ForExecutable("mitcad.exe");
        Assert.False(mitCad.IsGlobal);
        Assert.Equal(MitCadNavigationMode.OpenSPMouseBridge,
            mitCad.MitCadNavigationMode);
        Assert.Equal(5, mitCad.Buttons.Count(binding => binding.Key is >= 13 and <= 17));

        var expectedTaps = new[]
        {
            "sketch.create", "solid.extrude", "solid.revolve", "solid.fillet", "solid.hole"
        };
        var expectedHolds = new[]
        {
            "solid.press_pull", "solid.draft", "solid.loft", "solid.chamfer", "solid.shell"
        };
        for (var index = 0; index < 5; index++)
        {
            var binding = document.ResolveButton(mitCad, 13 + index)!;
            Assert.Equal(expectedTaps[index], binding.ShortAction.Value);
            Assert.Equal(expectedHolds[index], binding.LongAction.Value);
            Assert.StartsWith("builtin:mitcad-tool-", binding.ShortIconPath);
            Assert.StartsWith("builtin:mitcad-tool-", binding.LongIconPath);
            Assert.Equal(binding.ShortIconPath,
                StarterIconCatalog.ForButton(mitCad, null, 13 + index, held: false));
        }
        var sketch = Assert.Single(mitCad.Contexts,
            context => context.Id == "mitcad.sketch");
        Assert.Equal("Sketch", sketch.Name);
        Assert.Equal("sketch.line", document.ResolveButton(mitCad, 13,
            "mitcad.sketch")?.ShortAction.Value);
        Assert.Equal("sketch.mirror", document.ResolveButton(mitCad, 17,
            "mitcad.sketch")?.LongAction.Value);
    }

    [Fact]
    public void SchemaTenFillsOnlyMissingKeysInExistingMitCadProfile()
    {
        var path = Path.Combine(Path.GetTempPath(),
            "openspmouse-mitcad-v10-" + Guid.NewGuid() + ".json");
        const string original = """
            {"SchemaVersion":10,"LcdBrightnessPercent":93,"Profiles":[
              {"Name":"Global","IsGlobal":true},
              {"Name":"My MitCad","Executable":"MitCad.exe",
               "MitCadNavigationMode":"OpenSPMouseBridge",
               "Buttons":[{"Key":13,"ShortLabel":"My custom key",
                 "ShortAction":{"Kind":"Shortcut","Value":"Ctrl+K"},
                 "LongAction":{"Kind":"None"}}]}
            ]}
            """;
        try
        {
            File.WriteAllText(path, original);
            var store = new ProfileStore(path);
            var loaded = store.Load();
            var profile = loaded.ForExecutable("MitCad.exe");
            Assert.Equal(ProfileDocument.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.Equal(93, loaded.LcdBrightnessPercent);
            Assert.Equal("My MitCad", profile.Name);
            Assert.Equal(MitCadNavigationMode.OpenSPMouseBridge,
                profile.MitCadNavigationMode);
            Assert.Equal("Ctrl+K", profile.Buttons.Single(binding => binding.Key == 13)
                .ShortAction.Value);
            Assert.Equal(5, profile.Buttons.Count(binding => binding.Key is >= 13 and <= 17));
            Assert.Equal("solid.extrude", profile.Buttons.Single(binding => binding.Key == 14)
                .ShortAction.Value);
            Assert.Contains(profile.Contexts, context => context.Id == "mitcad.sketch");
            Assert.True(loaded.HasUnsavedProfileMigration);
            Assert.Equal(original, File.ReadAllText(path));

            store.Save(loaded);
            Assert.False(store.Load().HasUnsavedProfileMigration);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void MitCadToolDropdownNamesEveryStockAction()
    {
        var mitCad = new ProfileDocument().ForExecutable("mitcad.exe");
        var presets = ActionPresetCatalog.ForProfile(mitCad, null);
        foreach (var binding in mitCad.Buttons.Where(item => item.Key is >= 13 and <= 17))
        foreach (var action in new[] { binding.ShortAction, binding.LongAction })
        {
            var choice = ActionPresetCatalog.Match(presets, action.Kind, action.Value);
            Assert.StartsWith("MitCad tool · ", choice.Label);
            Assert.StartsWith("builtin:mitcad-tool-", choice.SuggestedIcon);
        }
        foreach (var binding in mitCad.Contexts.Single(context => context.Id == "mitcad.sketch")
                     .Buttons)
        foreach (var action in new[] { binding.ShortAction, binding.LongAction })
        {
            var choice = ActionPresetCatalog.Match(presets, action.Kind, action.Value);
            Assert.StartsWith("MitCad tool · ", choice.Label);
            Assert.StartsWith("builtin:mitcad-sketch-", choice.SuggestedIcon);
        }
    }
}
