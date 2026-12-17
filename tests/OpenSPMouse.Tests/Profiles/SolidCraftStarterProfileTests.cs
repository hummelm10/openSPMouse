using OpenSPMouse.App;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Profiles;

public sealed class SolidCraftStarterProfileTests
{
    [Fact]
    public void NewDocumentHasEditableDesignTabAndSketchToolPages()
    {
        var document = new ProfileDocument();
        var profile = document.ForExecutable("solidcraft.exe");
        Assert.False(profile.IsGlobal);
        Assert.Equal("SolidCraft", profile.Name);
        Assert.Equal(5, profile.Buttons.Count(binding => binding.Key is >= 13 and <= 17));
        var model = profile.Contexts.Single(context => context.Id == "solidcraft.tab.solid");
        Assert.Equal("Model", model.Name);
        Assert.Empty(model.Buttons);
        Assert.Equal("solid.extrude", document.ResolveButton(profile, 14,
            "solidcraft.tab.solid")?.ShortAction.Value);
        Assert.Equal("sketch.create", document.ResolveButton(profile, 13,
            "solidcraft.tab.surface")?.ShortAction.Value);
        Assert.Equal("surface.extrude", document.ResolveButton(profile, 14,
            "solidcraft.tab.surface")?.ShortAction.Value);
        Assert.Equal("surface.patch", document.ResolveButton(profile, 13,
            "solidcraft.tab.surface")?.LongAction.Value);
        Assert.Equal("sketch.line", document.ResolveButton(profile, 13,
            "solidcraft.sketch")?.ShortAction.Value);
        Assert.Equal("sketch.mirror", document.ResolveButton(profile, 17,
            "solidcraft.sketch")?.LongAction.Value);

        Assert.Equal(new[]
        {
            "solidcraft.tab.solid", "solidcraft.tab.surface", "solidcraft.sketch",
            "solidcraft.tab.assemble", "solidcraft.tab.insert", "solidcraft.tab.inspect",
            "solidcraft.tab.annotate", "solidcraft.tab.manage", "solidcraft.tab.view",
            "solidcraft.tab.sheetmetal", "solidcraft.tab.weldments"
        }, profile.Contexts.Select(context => context.Id));

        var pages = new[] { (Context: (string?)null, Bindings: profile.Buttons) }
            .Concat(profile.Contexts.Where(context => context.Id != "solidcraft.tab.solid")
                .Select(context => (Context: (string?)context.Id, Bindings: context.Buttons)));
        foreach (var page in pages)
        {
            Assert.Equal(5, page.Bindings.Count(binding => binding.Key is >= 13 and <= 17));
            foreach (var binding in page.Bindings.Where(item => item.Key is >= 13 and <= 17))
            {
                Assert.Equal(ButtonActionKind.AppCommand, binding.ShortAction.Kind);
                Assert.Equal(page.Context == "solidcraft.tab.annotate"
                    ? ButtonActionKind.Shortcut : ButtonActionKind.AppCommand,
                    binding.LongAction.Kind);
                foreach (var held in new[] { false, true })
                {
                    var icon = held ? binding.LongIconPath : binding.ShortIconPath;
                    Assert.StartsWith("builtin:", icon);
                    Assert.Equal(icon, StarterIconCatalog.ForButton(profile,
                        page.Context, binding.Key, held));
                    Assert.True(File.Exists(LcdPreviewRenderer.ResolveIconPath(icon)!),
                        $"Missing SolidCraft icon {icon}");
                }
            }
        }
        Assert.Equal("bottom", document.ResolveButton(profile, 3)?.LongAction.Value);
        Assert.Equal("left", document.ResolveButton(profile, 5)?.LongAction.Value);
        Assert.Equal("back", document.ResolveButton(profile, 6)?.LongAction.Value);
    }

    [Fact]
    public void SchemaThirteenAddsStarterWithoutChangingLocalEditsOrDiskUntilSave()
    {
        var path = Path.Combine(Path.GetTempPath(),
            "openspmouse-solidcraft-v13-" + Guid.NewGuid() + ".json");
        const string original = """
            {"SchemaVersion":13,"LcdBrightnessPercent":87,"Profiles":[
              {"Name":"Global","IsGlobal":true,"Buttons":[
                {"Key":15,"ShortLabel":"My global third key",
                 "ShortAction":{"Kind":"Shortcut","Value":"Ctrl+K"}}]},
              {"Name":"My SolidCraft","Executable":"C:\\Apps\\SolidCraft.exe",
               "Buttons":[
                 {"Key":13,"ShortLabel":"My first key",
                  "ShortAction":{"Kind":"Shortcut","Value":"Ctrl+M"}},
                 {"Key":14,"ShortLabel":"No second key",
                  "ShortAction":{"Kind":"None"}}],
               "Contexts":[{"Id":"solidcraft.tab.surface","Name":"My Surface",
                 "Buttons":[{"Key":17,"ShortLabel":"My Surface fifth key",
                   "ShortAction":{"Kind":"Shortcut","Value":"Ctrl+Q"}}]}]}
            ]}
            """;
        try
        {
            File.WriteAllText(path, original);
            var store = new ProfileStore(path);
            var loaded = store.Load();
            var profile = loaded.ForExecutable("C:\\Apps\\SolidCraft.exe");

            Assert.Equal(ProfileDocument.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.Equal(87, loaded.LcdBrightnessPercent);
            Assert.Equal("My SolidCraft", profile.Name);
            Assert.Equal("Ctrl+M", loaded.ResolveButton(profile, 13)?.ShortAction.Value);
            Assert.Equal(ButtonActionKind.None,
                loaded.ResolveButton(profile, 14)?.ShortAction.Kind);
            Assert.Equal("Ctrl+K", loaded.ResolveButton(profile, 15)?.ShortAction.Value);
            Assert.Equal("solid.fillet", loaded.ResolveButton(profile, 16)?.ShortAction.Value);
            Assert.Equal("solid.hole", loaded.ResolveButton(profile, 17)?.ShortAction.Value);
            Assert.Equal("My Surface", profile.Contexts.Single(context =>
                context.Id == "solidcraft.tab.surface").Name);
            Assert.Equal("Ctrl+Q", loaded.ResolveButton(profile, 17,
                "solidcraft.tab.surface")?.ShortAction.Value);
            Assert.Equal("Ctrl+M", loaded.ResolveButton(profile, 13,
                "solidcraft.sketch")?.ShortAction.Value);
            Assert.Equal("sketch.mirror", loaded.ResolveButton(profile, 17,
                "solidcraft.sketch")?.LongAction.Value);
            Assert.Equal("Ctrl+M", loaded.ResolveButton(profile, 13,
                "solidcraft.tab.assemble")?.ShortAction.Value);
            Assert.Equal("joint.rigid_group", loaded.ResolveButton(profile, 16,
                "solidcraft.tab.assemble")?.ShortAction.Value);
            Assert.True(loaded.HasUnsavedProfileMigration);
            Assert.Equal(original, File.ReadAllText(path));

            store.Save(loaded);
            Assert.False(store.Load().HasUnsavedProfileMigration);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ActionPickerNamesEverySolidCraftStarterTool()
    {
        var profile = new ProfileDocument().ForExecutable("solidcraft.exe");
        foreach (var context in new string?[] { null }
                     .Concat(profile.Contexts.Where(item => item.Id != "solidcraft.tab.solid")
                         .Select(item => (string?)item.Id)))
        {
            var choices = ActionPresetCatalog.ForProfile(profile, context);
            for (var key = 13; key <= 17; key++)
            {
                var binding = new ProfileDocument().ResolveButton(profile, key, context)!;
                foreach (var (action, icon) in new[]
                         {
                             (binding.ShortAction, binding.ShortIconPath),
                             (binding.LongAction, binding.LongIconPath)
                         })
                {
                    var choice = ActionPresetCatalog.Match(choices, action.Kind, action.Value);
                    Assert.StartsWith(action.Kind == ButtonActionKind.Shortcut
                        ? "Shortcut · " : "SolidCraft · ", choice.Label);
                    Assert.Equal(icon, choice.SuggestedIcon);
                }
            }
        }
    }

    [Fact]
    public void ExistingStockSolidContextLabelBecomesModelWithoutChangingCustomName()
    {
        var path = Path.Combine(Path.GetTempPath(),
            "openspmouse-solidcraft-label-" + Guid.NewGuid() + ".json");
        try
        {
            var store = new ProfileStore(path);
            var document = new ProfileDocument();
            var profile = document.ForExecutable("solidcraft.exe");
            profile.Contexts.Single(context => context.Id == "solidcraft.tab.solid")
                .Name = "Solid";
            store.Save(document);
            File.WriteAllText(path, File.ReadAllText(path).Replace(
                $"\"SchemaVersion\": {ProfileDocument.CurrentSchemaVersion}", "\"SchemaVersion\": 14", StringComparison.Ordinal));

            var loaded = store.Load();
            Assert.Equal("Model", loaded.ForExecutable("solidcraft.exe").Contexts
                .Single(context => context.Id == "solidcraft.tab.solid").Name);
            Assert.True(loaded.HasUnsavedProfileMigration);

            loaded.ForExecutable("solidcraft.exe").Contexts.Single(context =>
                context.Id == "solidcraft.tab.solid").Name = "My Main Page";
            store.Save(loaded);
            var custom = store.Load();
            Assert.Equal("My Main Page", custom.ForExecutable("solidcraft.exe").Contexts
                .Single(context => context.Id == "solidcraft.tab.solid").Name);
            Assert.False(custom.HasUnsavedProfileMigration);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void EarlyStockSurfaceKeyOneBecomesCreateSketchButCustomBindingStays()
    {
        var path = Path.Combine(Path.GetTempPath(),
            "openspmouse-solidcraft-surface-" + Guid.NewGuid() + ".json");
        try
        {
            var store = new ProfileStore(path);
            var document = new ProfileDocument();
            var profile = document.ForExecutable("solidcraft.exe");
            var surface = profile.Contexts.Single(context =>
                context.Id == "solidcraft.tab.surface");
            SetPreviousSurfaceFirstButton(surface.Buttons[0]);
            store.Save(document);
            File.WriteAllText(path, File.ReadAllText(path).Replace(
                $"\"SchemaVersion\": {ProfileDocument.CurrentSchemaVersion}", "\"SchemaVersion\": 14", StringComparison.Ordinal));
            var loaded = store.Load();
            Assert.Equal("sketch.create", loaded.ResolveButton(
                loaded.ForExecutable("solidcraft.exe"), 13,
                "solidcraft.tab.surface")?.ShortAction.Value);
            Assert.Equal("surface.extrude", loaded.ResolveButton(
                loaded.ForExecutable("solidcraft.exe"), 14,
                "solidcraft.tab.surface")?.ShortAction.Value);
            Assert.True(loaded.HasUnsavedProfileMigration);

            var edited = loaded.ForExecutable("solidcraft.exe").Contexts.Single(context =>
                context.Id == "solidcraft.tab.surface");
            SetPreviousSurfaceFirstButton(edited.Buttons[0]);
            edited.Buttons[0].ShortLabel = "My Surface Extrude";
            store.Save(loaded);
            var custom = store.Load();
            Assert.Equal("surface.extrude", custom.ResolveButton(
                custom.ForExecutable("solidcraft.exe"), 13,
                "solidcraft.tab.surface")?.ShortAction.Value);
            Assert.Equal("My Surface Extrude", custom.ResolveButton(
                custom.ForExecutable("solidcraft.exe"), 13,
                "solidcraft.tab.surface")?.ShortLabel);
            Assert.False(custom.HasUnsavedProfileMigration);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SchemaFourteenPickerSketchVariantReceivesNewIconAndHold()
    {
        var path = Path.Combine(Path.GetTempPath(),
            "openspmouse-solidcraft-picker-" + Guid.NewGuid() + ".json");
        try
        {
            var store = new ProfileStore(path);
            var document = new ProfileDocument();
            SetPreviousSurfaceSketchPickerBinding(SurfaceKeyOne(document));
            store.Save(document);
            var original = DowngradeToSchemaFourteen(path);

            var loaded = store.Load();
            var binding = SurfaceKeyOne(loaded);
            Assert.Equal("sketch.create", binding.ShortAction.Value);
            Assert.Equal("builtin:mitcad-tool-create-sketch", binding.ShortIconPath);
            Assert.Equal("Patch", binding.LongLabel);
            Assert.Equal("surface.patch", binding.LongAction.Value);
            Assert.Equal("builtin:fusion-tool-surface-patch", binding.LongIconPath);
            Assert.Equal(original, File.ReadAllText(path));
            Assert.True(loaded.HasUnsavedProfileMigration);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("label")]
    [InlineData("short icon")]
    [InlineData("hold action")]
    [InlineData("hold icon")]
    public void SchemaFourteenPickerVariantPreservesFurtherUserEdits(string edit)
    {
        var path = Path.Combine(Path.GetTempPath(),
            "openspmouse-solidcraft-picker-custom-" + Guid.NewGuid() + ".json");
        try
        {
            var store = new ProfileStore(path);
            var document = new ProfileDocument();
            var binding = SurfaceKeyOne(document);
            SetPreviousSurfaceSketchPickerBinding(binding);
            switch (edit)
            {
                case "label": binding.ShortLabel = "My Sketch"; break;
                case "short icon": binding.ShortIconPath = @"C:\Images\mine.png"; break;
                case "hold action": binding.LongAction.Value = "surface.offset"; break;
                case "hold icon": binding.LongIconPath = @"C:\Images\hold.png"; break;
            }
            store.Save(document);
            DowngradeToSchemaFourteen(path);

            var migrated = SurfaceKeyOne(store.Load());
            Assert.Equal("sketch.create", migrated.ShortAction.Value);
            Assert.Equal("Ruled", migrated.LongLabel);
            Assert.Equal(edit == "hold action" ? "surface.offset" : "surface.ruled",
                migrated.LongAction.Value);
            Assert.Equal(edit == "label" ? "My Sketch" : "Create Sketch",
                migrated.ShortLabel);
            Assert.Equal(edit == "short icon" ? @"C:\Images\mine.png" :
                "builtin:fusion-tool-surface-extrude", migrated.ShortIconPath);
            Assert.Equal(edit == "hold icon" ? @"C:\Images\hold.png" :
                "builtin:fusion-tool-surface-ruled", migrated.LongIconPath);
        }
        finally { File.Delete(path); }
    }

    private static ButtonBinding SurfaceKeyOne(ProfileDocument document) =>
        document.ForExecutable("solidcraft.exe").Contexts.Single(context =>
            context.Id == "solidcraft.tab.surface").Buttons.Single(button => button.Key == 13);

    private static void SetPreviousSurfaceSketchPickerBinding(ButtonBinding binding)
    {
        SetPreviousSurfaceFirstButton(binding);
        binding.ShortLabel = "Create Sketch";
        binding.ShortAction = new ButtonAction
        {
            Kind = ButtonActionKind.AppCommand,
            Value = "sketch.create"
        };
    }

    private static string DowngradeToSchemaFourteen(string path)
    {
        var original = File.ReadAllText(path).Replace(
            $"\"SchemaVersion\": {ProfileDocument.CurrentSchemaVersion}", "\"SchemaVersion\": 14", StringComparison.Ordinal);
        File.WriteAllText(path, original);
        return original;
    }

    [Fact]
    public void SchemaFourteenAddsRemainingPagesButPreservesEditedMainKey()
    {
        var path = Path.Combine(Path.GetTempPath(),
            "openspmouse-solidcraft-tabs-" + Guid.NewGuid() + ".json");
        try
        {
            var store = new ProfileStore(path);
            var document = new ProfileDocument();
            var profile = document.ForExecutable("solidcraft.exe");
            profile.Contexts.RemoveAll(context =>
                context.Id is not ("solidcraft.tab.solid" or "solidcraft.tab.surface" or
                    "solidcraft.sketch"));
            var edited = profile.Buttons.Single(button => button.Key == 14);
            edited.ShortLabel = "My Extrude";
            edited.ShortAction = new ButtonAction
            {
                Kind = ButtonActionKind.Shortcut, Value = "Ctrl+Shift+E"
            };
            store.Save(document);
            var oldFile = File.ReadAllText(path).Replace(
                $"\"SchemaVersion\": {ProfileDocument.CurrentSchemaVersion}", "\"SchemaVersion\": 14", StringComparison.Ordinal);
            File.WriteAllText(path, oldFile);

            var loaded = store.Load();
            var migrated = loaded.ForExecutable("solidcraft.exe");
            Assert.Equal(11, migrated.Contexts.Count);
            Assert.Equal("Ctrl+Shift+E", loaded.ResolveButton(migrated, 14,
                "solidcraft.tab.assemble")?.ShortAction.Value);
            Assert.Equal("Ctrl+Shift+E", loaded.ResolveButton(migrated, 14,
                "solidcraft.tab.weldments")?.ShortAction.Value);
            Assert.Equal("weld.create", loaded.ResolveButton(migrated, 15,
                "solidcraft.tab.weldments")?.ShortAction.Value);
            Assert.Equal("joint.rigid_group", loaded.ResolveButton(migrated, 16,
                "solidcraft.tab.assemble")?.ShortAction.Value);
            Assert.Equal(oldFile, File.ReadAllText(path));
            Assert.True(loaded.HasUnsavedProfileMigration);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void CurrentSchemaKeepsIntentionallyRestoredPreviousSurfaceBinding()
    {
        var path = Path.Combine(Path.GetTempPath(),
            "openspmouse-solidcraft-restore-" + Guid.NewGuid() + ".json");
        try
        {
            var store = new ProfileStore(path);
            var document = new ProfileDocument();
            var binding = document.ForExecutable("solidcraft.exe").Contexts.Single(context =>
                context.Id == "solidcraft.tab.surface").Buttons.Single(button => button.Key == 13);
            SetPreviousSurfaceFirstButton(binding);
            store.Save(document);
            var loaded = store.Load();
            Assert.Equal("surface.extrude", loaded.ResolveButton(
                loaded.ForExecutable("solidcraft.exe"), 13,
                "solidcraft.tab.surface")?.ShortAction.Value);
            Assert.False(loaded.HasUnsavedProfileMigration);
        }
        finally { File.Delete(path); }
    }

    private static void SetPreviousSurfaceFirstButton(ButtonBinding binding)
    {
        binding.ShortLabel = "Extrude";
        binding.ShortIconPath = "builtin:fusion-tool-surface-extrude";
        binding.ShortAction = new ButtonAction
        {
            Kind = ButtonActionKind.AppCommand,
            Value = "surface.extrude"
        };
        binding.LongLabel = "Ruled";
        binding.LongIconPath = "builtin:fusion-tool-surface-ruled";
        binding.LongAction = new ButtonAction
        {
            Kind = ButtonActionKind.AppCommand,
            Value = "surface.ruled"
        };
    }
}
