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
        Assert.Empty(mitCad.Contexts.Single(context => context.Id == "mitcad.tab.solid").Buttons);
        Assert.Equal("solid.extrude", document.ResolveButton(mitCad, 14,
            "mitcad.tab.solid")?.ShortAction.Value);
        Assert.Equal("surface.extrude", document.ResolveButton(mitCad, 13,
            "mitcad.tab.surface")?.ShortAction.Value);
        Assert.Equal("surface.ruled", document.ResolveButton(mitCad, 13,
            "mitcad.tab.surface")?.LongAction.Value);
        Assert.Equal("build.profile", document.ResolveButton(mitCad, 13,
            "mitcad.tab.build")?.ShortAction.Value);
        Assert.Equal("manage.recompute_all", document.ResolveButton(mitCad, 13,
            "mitcad.tab.manage")?.ShortAction.Value);
        Assert.Equal("inspect.symmetry_check", document.ResolveButton(mitCad, 17,
            "mitcad.tab.manage")?.LongAction.Value);
        Assert.Equal(6, mitCad.Contexts.Count(context => context.Id.StartsWith("mitcad.tab.")));
        foreach (var tab in mitCad.Contexts.Where(context =>
                     context.Id.StartsWith("mitcad.tab.") && context.Id != "mitcad.tab.solid"))
        {
            Assert.Equal(5, tab.Buttons.Count);
            Assert.All(tab.Buttons, binding =>
            {
                Assert.Equal(ButtonActionKind.AppCommand, binding.ShortAction.Kind);
                Assert.Equal(ButtonActionKind.AppCommand, binding.LongAction.Kind);
                Assert.StartsWith("builtin:", binding.ShortIconPath);
                Assert.StartsWith("builtin:", binding.LongIconPath);
                foreach (var icon in new[] { binding.ShortIconPath, binding.LongIconPath })
                    Assert.True(File.Exists(LcdPreviewRenderer.ResolveIconPath(icon)!),
                        $"Missing packaged MitCad icon {icon}");
            });
        }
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
        foreach (var context in mitCad.Contexts.Where(item =>
                     item.Id.StartsWith("mitcad.tab.") && item.Id != "mitcad.tab.solid"))
        {
            var choices = ActionPresetCatalog.ForProfile(mitCad, context.Id);
            foreach (var binding in context.Buttons)
            foreach (var action in new[] { binding.ShortAction, binding.LongAction })
            {
                var choice = ActionPresetCatalog.Match(choices, action.Kind, action.Value);
                Assert.StartsWith("MitCad tool · ", choice.Label);
                Assert.StartsWith("builtin:", choice.SuggestedIcon);
            }
        }
    }

    [Fact]
    public void SchemaElevenAddsTabsWithoutOverridingEditedMainKeysOrContexts()
    {
        var path = Path.Combine(Path.GetTempPath(),
            "openspmouse-mitcad-v11-" + Guid.NewGuid() + ".json");
        const string original = """
            {"SchemaVersion":11,"LcdBrightnessPercent":91,"Profiles":[
              {"Name":"Global","IsGlobal":true},
              {"Name":"My MitCad","Executable":"mitcad.exe",
               "MitCadNavigationMode":"OpenSPMouseBridge",
               "Buttons":[
                 {"Key":13,"ShortLabel":"Custom 1",
                  "ShortAction":{"Kind":"Shortcut","Value":"Ctrl+K"}},
                 {"Key":14,"ShortLabel":"Extrude","LongLabel":"Draft",
                  "ShortIconPath":"builtin:mitcad-tool-extrude",
                  "LongIconPath":"builtin:mitcad-tool-draft",
                  "ShortAction":{"Kind":"AppCommand","Value":"solid.extrude"},
                  "LongAction":{"Kind":"AppCommand","Value":"solid.draft"}}],
               "Contexts":[{"Id":"mitcad.tab.surface","Name":"My Surface",
                 "Buttons":[{"Key":15,"ShortLabel":"My tool",
                   "ShortAction":{"Kind":"Shortcut","Value":"Ctrl+M"}}]}]}
            ]}
            """;
        try
        {
            File.WriteAllText(path, original);
            var document = new ProfileStore(path).Load();
            var profile = document.ForExecutable("mitcad.exe");
            Assert.Equal(ProfileDocument.CurrentSchemaVersion, document.SchemaVersion);
            Assert.Equal(91, document.LcdBrightnessPercent);
            Assert.Equal(MitCadNavigationMode.OpenSPMouseBridge, profile.MitCadNavigationMode);
            Assert.Equal("Ctrl+K", document.ResolveButton(profile, 13,
                "mitcad.tab.sheetparts")?.ShortAction.Value);
            Assert.Equal("sheet.flange", document.ResolveButton(profile, 14,
                "mitcad.tab.sheetparts")?.ShortAction.Value);
            Assert.Equal("My Surface", profile.Contexts.Single(context =>
                context.Id == "mitcad.tab.surface").Name);
            Assert.Equal("Ctrl+M", document.ResolveButton(profile, 15,
                "mitcad.tab.surface")?.ShortAction.Value);
            Assert.True(document.HasUnsavedProfileMigration);
            Assert.Equal(original, File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SchemaTwelveRestoresMissingManagePageWithoutReplacingOtherTabs()
    {
        var path = Path.Combine(Path.GetTempPath(),
            "openspmouse-mitcad-v12-" + Guid.NewGuid() + ".json");
        const string original = """
            {"SchemaVersion":12,"LcdBrightnessPercent":100,"Profiles":[
              {"Name":"Global","IsGlobal":true},
              {"Name":"MitCad","Executable":"mitcad.exe",
               "MitCadNavigationMode":"OpenSPMouseBridge",
               "Buttons":[
                 {"Key":13,"ShortLabel":"My key",
                  "ShortAction":{"Kind":"Shortcut","Value":"Ctrl+K"}},
                 {"Key":14,"ShortLabel":"Extrude","LongLabel":"Draft",
                  "ShortIconPath":"builtin:mitcad-tool-extrude",
                  "LongIconPath":"builtin:mitcad-tool-draft",
                  "ShortAction":{"Kind":"AppCommand","Value":"solid.extrude"},
                  "LongAction":{"Kind":"AppCommand","Value":"solid.draft"}}],
               "Contexts":[{"Id":"mitcad.tab.surface","Name":"My Surface",
                 "Buttons":[{"Key":15,"ShortLabel":"My surface key"}]}]}
            ]}
            """;
        try
        {
            File.WriteAllText(path, original);
            var loaded = new ProfileStore(path).Load();
            var profile = loaded.ForExecutable("mitcad.exe");

            Assert.Equal(ProfileDocument.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.Equal("My Surface", profile.Contexts.Single(context =>
                context.Id == "mitcad.tab.surface").Name);
            Assert.Equal("My surface key", loaded.ResolveButton(profile, 15,
                "mitcad.tab.surface")?.ShortLabel);
            Assert.Equal("Ctrl+K", loaded.ResolveButton(profile, 13,
                "mitcad.tab.manage")?.ShortAction.Value);
            Assert.Equal("manage.favorite_parameters", loaded.ResolveButton(profile, 14,
                "mitcad.tab.manage")?.ShortAction.Value);
            Assert.True(loaded.HasUnsavedProfileMigration);
            Assert.Equal(original, File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }
}
