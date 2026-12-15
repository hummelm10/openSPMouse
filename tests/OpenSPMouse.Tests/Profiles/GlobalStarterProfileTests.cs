using System.Text.Json;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Profiles;

public sealed class GlobalStarterProfileTests
{
    [Fact]
    public void FreshGlobalProfileUsesMouseFunctionsAndSeparateRollKeys()
    {
        var document = new ProfileDocument();
        var global = document.GlobalProfile;
        var expected = new (int Key, ButtonActionKind Kind, string Icon,
            string Hold, string HoldIcon)[]
        {
            (13, ButtonActionKind.MouseLeftClick, "builtin:generic-mouse-left",
                "Ctrl+Z", "builtin:generic-undo"),
            (14, ButtonActionKind.MouseRightClick, "builtin:generic-mouse-right",
                "Ctrl+Y", "builtin:generic-redo"),
            (15, ButtonActionKind.MouseMiddleClick, "builtin:generic-mouse-middle",
                "Ctrl+C", "builtin:generic-copy"),
            (16, ButtonActionKind.WheelUp, "builtin:generic-wheel-up",
                "Ctrl+V", "builtin:generic-paste"),
            (17, ButtonActionKind.WheelDown, "builtin:generic-wheel-down",
                "Ctrl+X", "builtin:generic-cut")
        };

        foreach (var (key, kind, icon, hold, holdIcon) in expected)
        {
            var binding = Assert.Single(global.Buttons, button => button.Key == key);
            Assert.Equal(kind, binding.ShortAction.Kind);
            Assert.Equal(icon, binding.ShortIconPath);
            Assert.Equal(ButtonActionKind.Shortcut, binding.LongAction.Kind);
            Assert.Equal(hold, binding.LongAction.Value);
            Assert.Equal(holdIcon, binding.LongIconPath);
            Assert.False(string.IsNullOrWhiteSpace(binding.LongLabel));
        }
        Assert.Equal("view:roll90", document.ResolveButton(global, 9)?.ShortAction.Value);
        Assert.Equal("view:roll90-ccw", document.ResolveButton(global, 10)?.ShortAction.Value);
        Assert.Equal(ButtonActionKind.None, document.ResolveButton(global, 9)?.LongAction.Kind);
        Assert.Equal(ButtonActionKind.None, document.ResolveButton(global, 10)?.LongAction.Kind);

        var fusion = document.ForExecutable("Fusion360.exe");
        Assert.Equal("tool:create-sketch", document.ResolveButton(fusion, 13)?.ShortAction.Value);
        Assert.Equal("tool:surface-extrude", document.ResolveButton(fusion, 13,
            "fusion.tab.surfacetab")?.ShortAction.Value);
        Assert.Equal("L", document.ResolveButton(fusion, 13, "fusion.sketch")?.ShortAction.Value);
        Assert.Equal("view:roll90", document.ResolveButton(fusion, 9)?.ShortAction.Value);
    }

    [Fact]
    public void SchemaFiveUpgradeAddsOnlyAbsentGlobalKeysAndPreservesFusionPages()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-global-v5-" + Guid.NewGuid() + ".json");
        try
        {
            var old = new ProfileDocument { SchemaVersion = 5 };
            var global = old.GlobalProfile;
            global.Buttons.RemoveAll(button => button.Key is 9 or 13 or 16);
            global.Buttons.Single(button => button.Key == 14).ShortAction = new ButtonAction
                { Kind = ButtonActionKind.Shortcut, Value = "Ctrl+R" };
            global.Buttons.Single(button => button.Key == 15).ShortAction = new ButtonAction();
            var fusion = old.ForExecutable("Fusion360.exe");
            fusion.Contexts.RemoveAll(context => context.Id == "fusion.tab.surfacetab");
            var original = JsonSerializer.Serialize(old);
            File.WriteAllText(path, original);

            var store = new ProfileStore(path);
            var loaded = store.Load();
            var upgradedGlobal = loaded.GlobalProfile;
            var upgradedFusion = loaded.ForExecutable("Fusion360.exe");
            Assert.Equal(ProfileDocument.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.True(loaded.HasUnsavedProfileMigration);
            Assert.Equal(ButtonActionKind.MouseLeftClick,
                loaded.ResolveButton(upgradedGlobal, 13)?.ShortAction.Kind);
            Assert.Equal("Ctrl+R", loaded.ResolveButton(upgradedGlobal, 14)?.ShortAction.Value);
            Assert.Equal(ButtonActionKind.None,
                loaded.ResolveButton(upgradedGlobal, 15)?.ShortAction.Kind);
            Assert.Equal(ButtonActionKind.WheelUp,
                loaded.ResolveButton(upgradedGlobal, 16)?.ShortAction.Kind);
            Assert.Equal("view:roll90", loaded.ResolveButton(upgradedGlobal, 9)?.ShortAction.Value);
            Assert.Equal("view:roll90-ccw", loaded.ResolveButton(upgradedGlobal, 10)?.ShortAction.Value);
            Assert.Equal("tool:create-sketch", loaded.ResolveButton(upgradedFusion, 13)?.ShortAction.Value);
            Assert.Equal("L", loaded.ResolveButton(upgradedFusion, 13, "fusion.sketch")?.ShortAction.Value);
            Assert.DoesNotContain(upgradedFusion.Contexts,
                context => context.Id == "fusion.tab.surfacetab");
            Assert.Equal(original, File.ReadAllText(path));

            store.Save(loaded);
            upgradedGlobal.Buttons.RemoveAll(button => button.Key == 13);
            store.Save(loaded);
            var reloaded = store.Load();
            Assert.False(reloaded.HasUnsavedProfileMigration);
            Assert.DoesNotContain(reloaded.GlobalProfile.Buttons, button => button.Key == 13);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SchemaSixUpgradeAddsStockHoldsWithoutChangingEditedOrRemovedKeys()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-holds-v6-" + Guid.NewGuid() + ".json");
        try
        {
            var old = new ProfileDocument { SchemaVersion = 6, LcdBrightnessPercent = 73 };
            foreach (var profile in old.Profiles)
            {
                foreach (var binding in profile.Buttons.Where(button => button.Key is >= 13 and <= 17))
                    ClearHold(binding);
                foreach (var context in profile.Contexts)
                    foreach (var binding in context.Buttons.Where(button => button.Key is >= 13 and <= 17))
                        ClearHold(binding);
            }

            var global = old.GlobalProfile;
            global.Buttons.Single(button => button.Key == 14).ShortAction =
                new ButtonAction { Kind = ButtonActionKind.Shortcut, Value = "Ctrl+R" };
            global.Buttons.Single(button => button.Key == 15).ShortIconPath = "my-custom.png";
            global.Buttons.RemoveAll(button => button.Key == 17);

            var fusion = old.ForExecutable("Fusion360.exe");
            var fusionExtrude = fusion.Buttons.Single(button => button.Key == 14);
            fusionExtrude.LongLabel = "My hold";
            fusionExtrude.LongAction =
                new ButtonAction { Kind = ButtonActionKind.Shortcut, Value = "Ctrl+M" };
            fusion.Buttons.RemoveAll(button => button.Key == 15);
            var sketch = fusion.Contexts.Single(context => context.Id == "fusion.sketch");
            sketch.Buttons.Single(button => button.Key == 14).ShortIconPath = "my-sketch.png";
            sketch.Buttons.RemoveAll(button => button.Key == 15);
            var surface = fusion.Contexts.Single(context => context.Id == "fusion.tab.surfacetab");
            surface.Buttons.Single(button => button.Key == 14).LongAction =
                new ButtonAction { Kind = ButtonActionKind.Shortcut, Value = "Ctrl+K" };
            surface.Buttons.RemoveAll(button => button.Key == 15);

            var original = JsonSerializer.Serialize(old);
            File.WriteAllText(path, original);
            var store = new ProfileStore(path);
            var loaded = store.Load();
            var loadedFusion = loaded.ForExecutable("Fusion360.exe");
            Assert.Equal(ProfileDocument.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.Equal(73, loaded.LcdBrightnessPercent);
            Assert.True(loaded.HasUnsavedProfileMigration);
            Assert.Equal("Ctrl+Z", loaded.ResolveButton(loaded.GlobalProfile, 13)?.LongAction.Value);
            Assert.Equal("Ctrl+R", loaded.ResolveButton(loaded.GlobalProfile, 14)?.ShortAction.Value);
            Assert.Equal(ButtonActionKind.None,
                loaded.ResolveButton(loaded.GlobalProfile, 14)?.LongAction.Kind);
            Assert.Equal("my-custom.png", loaded.ResolveButton(loaded.GlobalProfile, 15)?.ShortIconPath);
            Assert.Equal(ButtonActionKind.None,
                loaded.ResolveButton(loaded.GlobalProfile, 15)?.LongAction.Kind);
            Assert.DoesNotContain(loaded.GlobalProfile.Buttons, button => button.Key == 17);

            Assert.Equal("tool:press-pull", loaded.ResolveButton(loadedFusion, 13)?.LongAction.Value);
            Assert.Equal("Ctrl+M", loaded.ResolveButton(loadedFusion, 14)?.LongAction.Value);
            Assert.DoesNotContain(loadedFusion.Buttons, button => button.Key == 15);
            Assert.Equal("tool:sketch-arc",
                loaded.ResolveButton(loadedFusion, 13, "fusion.sketch")?.LongAction.Value);
            Assert.Equal("my-sketch.png",
                loaded.ResolveButton(loadedFusion, 14, "fusion.sketch")?.ShortIconPath);
            Assert.Equal(ButtonActionKind.None,
                loaded.ResolveButton(loadedFusion, 14, "fusion.sketch")?.LongAction.Kind);
            Assert.DoesNotContain(loadedFusion.Contexts.Single(context =>
                context.Id == "fusion.sketch").Buttons, button => button.Key == 15);
            Assert.Equal("tool:surface-ruled",
                loaded.ResolveButton(loadedFusion, 13, "fusion.tab.surfacetab")?.LongAction.Value);
            Assert.Equal("tool:measure", loaded.ResolveButton(loadedFusion, 13,
                "fusion.tab.parameshbasefeaturetab")?.LongAction.Value);
            Assert.Equal("Ctrl+K",
                loaded.ResolveButton(loadedFusion, 14, "fusion.tab.surfacetab")?.LongAction.Value);
            Assert.DoesNotContain(loadedFusion.Contexts.Single(context =>
                context.Id == "fusion.tab.surfacetab").Buttons, button => button.Key == 15);
            Assert.Equal(original, File.ReadAllText(path));

            store.Save(loaded);
            var saved = File.ReadAllText(path);
            var reloaded = store.Load();
            Assert.False(reloaded.HasUnsavedProfileMigration);
            Assert.Equal(saved, File.ReadAllText(path));
            Assert.DoesNotContain(reloaded.GlobalProfile.Buttons, button => button.Key == 17);
        }
        finally { File.Delete(path); }
    }

    private static void ClearHold(ButtonBinding binding)
    {
        binding.LongLabel = string.Empty;
        binding.LongIconPath = null;
        binding.LongAction = new ButtonAction();
    }

    [Fact]
    public void RestoringMissingFusionProfileKeepsItsToolOverrides()
    {
        var document = new ProfileDocument();
        document.Profiles.RemoveAll(profile => !profile.IsGlobal);

        Assert.True(document.AddMissingStarterProfiles());
        var fusion = document.ForExecutable("Fusion360.exe");
        Assert.Equal("tool:create-sketch", document.ResolveButton(fusion, 13)?.ShortAction.Value);
        Assert.Equal("L", document.ResolveButton(fusion, 13, "fusion.sketch")?.ShortAction.Value);
        Assert.Equal("tool:surface-extrude", document.ResolveButton(fusion, 13,
            "fusion.tab.surfacetab")?.ShortAction.Value);
    }
}
