using System.Text.Json;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Profiles;

public sealed class FusionTabProfileTests
{
    private static readonly string[] ToolbarIds =
    [
        "solidtab", "surfacetab", "parameshoutertab", "formtab", "sheetmetaltab",
        "plastictab", "assemblytab", "managetab", "toolstab", "pcbtab", "pcb3dtab",
        "package3dtab", "basefeaturesolidtab", "basefeaturesurfacetab",
        "sketchtab", "editsnapshottab", "parameshbasefeaturetab"
    ];

    [Fact]
    public void NewFusionProfileHasToolPagesForAllCatalogedDesignTabs()
    {
        var document = new ProfileDocument();
        var fusion = document.ForExecutable("Fusion360.exe");

        Assert.Equal(ToolbarIds.Order(), fusion.Contexts.Where(context =>
            context.Id.StartsWith("fusion.tab.", StringComparison.Ordinal))
            .Select(context => context.Id["fusion.tab.".Length..]).Order());
        Assert.Equal("tool:create-sketch", document.ResolveButton(fusion, 13, "fusion.design")?.ShortAction.Value);
        Assert.Equal("tool:extrude", document.ResolveButton(fusion, 14, "fusion.tab.solidtab")?.ShortAction.Value);
        Assert.Equal("tool:surface-extrude", document.ResolveButton(fusion, 13,
            "fusion.tab.surfacetab")?.ShortAction.Value);
        Assert.Equal("tool:joint", document.ResolveButton(fusion, 14,
            "fusion.tab.assemblytab")?.ShortAction.Value);
        Assert.Equal("tool:pcb-profile", document.ResolveButton(fusion, 14,
            "fusion.tab.pcbtab")?.ShortAction.Value);
        var pcb3dTaps = new[]
        {
            "pcb3d-edit-outline", "pcb3d-define-board", "pcb3d-create-sketch",
            "pcb3d-hole", "pcb3d-move-component"
        };
        var pcb3dHolds = new[]
        {
            "pcb3d-flip-component", "pcb3d-link-2d", "pcb3d-settings",
            "measure", "interference"
        };
        for (var index = 0; index < 5; index++)
        {
            var button = document.ResolveButton(fusion, 13 + index, "fusion.tab.pcb3dtab");
            Assert.Equal("tool:" + pcb3dTaps[index], button?.ShortAction.Value);
            Assert.Equal("tool:" + pcb3dHolds[index], button?.LongAction.Value);
            Assert.Equal("builtin:fusion-tool-" + pcb3dTaps[index], button?.ShortIconPath);
            Assert.Equal("builtin:fusion-tool-" + pcb3dHolds[index], button?.LongIconPath);
        }
        Assert.Equal("L", document.ResolveButton(fusion, 13, "fusion.tab.sketchtab")?.ShortAction.Value);
        Assert.Equal("tool:measure", document.ResolveButton(fusion, 13,
            "fusion.tab.parameshbasefeaturetab")?.LongAction.Value);

        // Sparse pages carry explicit empty bindings so they do not inherit
        // unrelated Solid commands in their unused slots.
        Assert.Equal(ButtonActionKind.None, document.ResolveButton(fusion, 14,
            "fusion.tab.managetab")?.ShortAction.Kind);
        Assert.Equal(ButtonActionKind.None, document.ResolveButton(fusion, 17,
            "fusion.tab.package3dtab")?.ShortAction.Kind);
        Assert.Equal("fit", document.ResolveButton(fusion, 2, "fusion.tab.surfacetab")?.ShortAction.Value);

        foreach (var context in new[] { "fusion.design" }.Concat(
            ToolbarIds.Select(id => "fusion.tab." + id)))
        {
            for (var key = 13; key <= 17; key++)
            {
                var binding = document.ResolveButton(fusion, key, context);
                Assert.NotNull(binding);
                Assert.False(new[] { "fit", "top", "bottom", "left", "right", "front", "back", "iso" }
                    .Contains(binding.ShortAction.Value));
                Assert.NotEqual(ButtonActionKind.None, binding.LongAction.Kind);
                Assert.False(string.IsNullOrWhiteSpace(binding.LongLabel));
                Assert.False(string.IsNullOrWhiteSpace(binding.LongIconPath));
            }
        }
    }

    [Fact]
    public void SchemaFourMigrationReplacesOnlyExactStockViewsAndKeepsCustomKey()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-fusion-tab-v4-" + Guid.NewGuid() + ".json");
        const string oldProfile = """
            {"SchemaVersion":4,"LcdBrightnessPercent":88,"Profiles":[
              {"Name":"Global","IsGlobal":true},
              {"Name":"My Fusion","Executable":"Fusion360.exe","Buttons":[
                {"Key":13,"ShortLabel":"Fit","ShortIconPath":"builtin:fusion-design-fit",
                 "ShortAction":{"Kind":"AppCommand","Value":"fit"}},
                {"Key":14,"ShortLabel":"Top","LongLabel":"Bottom",
                 "ShortIconPath":"builtin:fusion-design-top",
                 "LongIconPath":"builtin:fusion-design-bottom",
                 "ShortAction":{"Kind":"AppCommand","Value":"top"},
                 "LongAction":{"Kind":"AppCommand","Value":"bottom"}},
                {"Key":15,"ShortLabel":"My command",
                 "ShortAction":{"Kind":"Shortcut","Value":"Ctrl+M"}},
                {"Key":16,"ShortLabel":"Right","LongLabel":"Left",
                 "ShortIconPath":"builtin:fusion-design-right",
                 "LongIconPath":"builtin:fusion-design-left",
                 "ShortAction":{"Kind":"AppCommand","Value":"right"},
                 "LongAction":{"Kind":"AppCommand","Value":"left"}},
                {"Key":17,"ShortLabel":"Isometric","ShortIconPath":"builtin:fusion-design-iso",
                 "ShortAction":{"Kind":"AppCommand","Value":"iso"}}
              ]}
            ]}
            """;
        try
        {
            File.WriteAllText(path, oldProfile);
            var store = new ProfileStore(path);
            var loaded = store.Load();
            var fusion = loaded.ForExecutable("Fusion360.exe");
            Assert.Equal(ProfileDocument.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.True(loaded.HasUnsavedProfileMigration);
            Assert.Equal(88, loaded.LcdBrightnessPercent);
            Assert.Equal("tool:create-sketch", loaded.ResolveButton(fusion, 13)?.ShortAction.Value);
            Assert.Equal("tool:extrude", loaded.ResolveButton(fusion, 14)?.ShortAction.Value);
            Assert.Equal("Ctrl+M", loaded.ResolveButton(fusion, 15)?.ShortAction.Value);
            Assert.Equal("Ctrl+M", loaded.ResolveButton(fusion, 15,
                "fusion.tab.surfacetab")?.ShortAction.Value);
            Assert.Equal("tool:fillet", loaded.ResolveButton(fusion, 16)?.ShortAction.Value);
            Assert.Equal("tool:hole", loaded.ResolveButton(fusion, 17)?.ShortAction.Value);
            Assert.Equal(oldProfile, File.ReadAllText(path));

            store.Save(loaded);
            Assert.False(store.Load().HasUnsavedProfileMigration);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void CurrentSchemaPreservesRemovedTabAndSketchOverrides()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-fusion-tab-removal-" + Guid.NewGuid() + ".json");
        try
        {
            var store = new ProfileStore(path);
            var document = new ProfileDocument();
            var fusion = document.ForExecutable("Fusion360.exe");
            var surface = fusion.Contexts.Single(context => context.Id == "fusion.tab.surfacetab");
            surface.Buttons.RemoveAll(binding => binding.Key == 14);
            var sketch = fusion.Contexts.Single(context => context.Id == "fusion.sketch");
            sketch.Buttons.RemoveAll(binding => binding.Key == 13);
            fusion.Buttons.RemoveAll(binding => binding.Key == 3);
            store.Save(document);

            var loaded = store.Load();
            var loadedFusion = loaded.ForExecutable("Fusion360.exe");
            Assert.False(loaded.HasUnsavedProfileMigration);
            Assert.DoesNotContain(loadedFusion.Contexts.Single(context =>
                context.Id == "fusion.tab.surfacetab").Buttons, binding => binding.Key == 14);
            Assert.DoesNotContain(loadedFusion.Contexts.Single(context =>
                context.Id == "fusion.sketch").Buttons, binding => binding.Key == 13);
            Assert.DoesNotContain(loadedFusion.Buttons, binding => binding.Key == 3);
            Assert.Equal("tool:extrude", loaded.ResolveButton(loadedFusion, 14,
                "fusion.tab.surfacetab")?.ShortAction.Value);
            Assert.Equal("tool:create-sketch", loaded.ResolveButton(loadedFusion, 13,
                "fusion.sketch")?.ShortAction.Value);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SchemaSevenUpgradesOnlyTheStockDirectMeshFirstHold()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-direct-mesh-v7-" + Guid.NewGuid() + ".json");
        try
        {
            var old = SchemaSevenDirectMeshDocument();
            var original = JsonSerializer.Serialize(old);
            File.WriteAllText(path, original);

            var store = new ProfileStore(path);
            var loaded = store.Load();
            var binding = loaded.ResolveButton(loaded.ForExecutable("Fusion360.exe"), 13,
                "fusion.tab.parameshbasefeaturetab");
            Assert.Equal(ProfileDocument.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.Equal(67, loaded.LcdBrightnessPercent);
            Assert.True(loaded.HasUnsavedProfileMigration);
            Assert.Equal("tool:insert-mesh", binding?.ShortAction.Value);
            Assert.Equal("Measure", binding?.LongLabel);
            Assert.Equal("tool:measure", binding?.LongAction.Value);
            Assert.Equal("builtin:fusion-tool-measure", binding?.LongIconPath);
            Assert.Equal(original, File.ReadAllText(path));

            store.Save(loaded);
            Assert.False(store.Load().HasUnsavedProfileMigration);
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData("icon")]
    [InlineData("action")]
    [InlineData("removed")]
    public void SchemaSevenPreservesCustomizedOrRemovedDirectMeshFirstHold(string variant)
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-direct-mesh-v7-" + Guid.NewGuid() + ".json");
        try
        {
            var old = SchemaSevenDirectMeshDocument();
            var direct = old.ForExecutable("Fusion360.exe").Contexts.Single(context =>
                context.Id == "fusion.tab.parameshbasefeaturetab");
            var binding = direct.Buttons.Single(button => button.Key == 13);
            switch (variant)
            {
                case "icon": binding.LongIconPath = "my-mesh-icon.png"; break;
                case "action": binding.LongAction = new ButtonAction
                    { Kind = ButtonActionKind.AppCommand, Value = "tool:mesh-smooth" }; break;
                case "removed": direct.Buttons.Remove(binding); break;
            }
            File.WriteAllText(path, JsonSerializer.Serialize(old));

            var loaded = new ProfileStore(path).Load();
            var loadedDirect = loaded.ForExecutable("Fusion360.exe").Contexts.Single(context =>
                context.Id == "fusion.tab.parameshbasefeaturetab");
            var result = loadedDirect.Buttons.FirstOrDefault(button => button.Key == 13);
            Assert.Equal(ProfileDocument.CurrentSchemaVersion, loaded.SchemaVersion);
            if (variant == "removed") Assert.Null(result);
            else
            {
                Assert.Equal("Tessellate", result?.LongLabel);
                Assert.Equal(variant == "action" ? "tool:mesh-smooth" : "tool:mesh-tessellate",
                    result?.LongAction.Value);
                Assert.Equal(variant == "icon" ? "my-mesh-icon.png" :
                    "builtin:fusion-tool-mesh-tessellate", result?.LongIconPath);
            }
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SchemaEightAddsOnlyNew3DPcbPageAndPreservesEditedDesignPcbPage()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-pcb3d-v8-" + Guid.NewGuid() + ".json");
        try
        {
            var old = new ProfileDocument { SchemaVersion = 8, LcdBrightnessPercent = 81 };
            var fusion = old.ForExecutable("Fusion360.exe");
            fusion.Contexts.RemoveAll(context => context.Id == "fusion.tab.pcb3dtab");
            fusion.Contexts.Single(context => context.Id == "fusion.tab.pcbtab")
                .Buttons.Single(button => button.Key == 13).ShortLabel = "My PCB";
            old.GlobalProfile.Buttons.Single(button => button.Key == 14).ShortAction =
                new ButtonAction { Kind = ButtonActionKind.Shortcut, Value = "Ctrl+R" };
            fusion.Buttons.Single(button => button.Key == 15).ShortAction =
                new ButtonAction { Kind = ButtonActionKind.Shortcut, Value = "Ctrl+Q" };
            var original = JsonSerializer.Serialize(old);
            File.WriteAllText(path, original);

            var store = new ProfileStore(path);
            var loaded = store.Load();
            var upgradedFusion = loaded.ForExecutable("Fusion360.exe");
            var newPage = Assert.Single(upgradedFusion.Contexts,
                context => context.Id == "fusion.tab.pcb3dtab");
            Assert.Equal(ProfileDocument.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.True(loaded.HasUnsavedProfileMigration);
            Assert.Equal(81, loaded.LcdBrightnessPercent);
            Assert.Equal("My PCB", upgradedFusion.Contexts.Single(context =>
                context.Id == "fusion.tab.pcbtab").Buttons.Single(button =>
                button.Key == 13).ShortLabel);
            Assert.DoesNotContain(newPage.Buttons, button => button.Key is 14 or 15);
            Assert.Equal("tool:pcb3d-edit-outline", loaded.ResolveButton(upgradedFusion, 13,
                newPage.Id)?.ShortAction.Value);
            Assert.Equal("Ctrl+R", loaded.GlobalProfile.Buttons.Single(button =>
                button.Key == 14).ShortAction.Value);
            Assert.Equal("tool:extrude", loaded.ResolveButton(upgradedFusion, 14,
                newPage.Id)?.ShortAction.Value);
            Assert.Equal("Ctrl+Q", loaded.ResolveButton(upgradedFusion, 15,
                newPage.Id)?.ShortAction.Value);
            Assert.Equal("tool:pcb3d-flip-component", loaded.ResolveButton(upgradedFusion, 13,
                newPage.Id)?.LongAction.Value);
            Assert.Equal(original, File.ReadAllText(path));

            store.Save(loaded);
            Assert.False(store.Load().HasUnsavedProfileMigration);
        }
        finally { File.Delete(path); }
    }

    private static ProfileDocument SchemaSevenDirectMeshDocument()
    {
        var document = new ProfileDocument { SchemaVersion = 7, LcdBrightnessPercent = 67 };
        var direct = document.ForExecutable("Fusion360.exe").Contexts.Single(context =>
            context.Id == "fusion.tab.parameshbasefeaturetab");
        var binding = direct.Buttons.Single(button => button.Key == 13);
        binding.LongLabel = "Tessellate";
        binding.LongIconPath = "builtin:fusion-tool-mesh-tessellate";
        binding.LongAction = new ButtonAction
            { Kind = ButtonActionKind.AppCommand, Value = "tool:mesh-tessellate" };
        return document;
    }
}
