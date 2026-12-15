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
        var expected = new (int Key, ButtonActionKind Kind, string Icon)[]
        {
            (13, ButtonActionKind.MouseLeftClick, "builtin:generic-mouse-left"),
            (14, ButtonActionKind.MouseRightClick, "builtin:generic-mouse-right"),
            (15, ButtonActionKind.MouseMiddleClick, "builtin:generic-mouse-middle"),
            (16, ButtonActionKind.WheelUp, "builtin:generic-wheel-up"),
            (17, ButtonActionKind.WheelDown, "builtin:generic-wheel-down")
        };

        foreach (var (key, kind, icon) in expected)
        {
            var binding = Assert.Single(global.Buttons, button => button.Key == key);
            Assert.Equal(kind, binding.ShortAction.Kind);
            Assert.Equal(icon, binding.ShortIconPath);
            Assert.Equal(ButtonActionKind.None, binding.LongAction.Kind);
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
            Assert.Equal(6, loaded.SchemaVersion);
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
    public void RestoringMissingFusionProfileInSchemaSixKeepsItsToolOverrides()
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
