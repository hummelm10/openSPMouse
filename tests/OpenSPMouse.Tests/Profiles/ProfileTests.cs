using OpenSPMouse.App;
using OpenSPMouse.Core;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Profiles;

public sealed class ProfileTests
{
    [Fact]
    public void AxisConfigurationAppliesDeadZoneInversionAndDominantMode()
    {
        var axes = new AxisConfiguration { DeadZone = 0.1, DominantAxisOnly = true };
        axes.Tx.Inverted = true;
        var output = axes.Apply(new MotionFrame(0.8, 0.4, 0, 0.2, 0, 0));
        Assert.True(output.Tx < -0.7);
        Assert.Equal(0, output.Ty);
        Assert.Equal(0, output.Rx);
    }

    [Fact]
    public void InvertingCapYReversesZoomWithoutChangingVerticalPan()
    {
        var axes = new AxisConfiguration { DeadZone = 0 };
        axes.Ty.Inverted = true;
        var output = axes.Apply(new MotionFrame(0, 0.6, 0.3, 0, 0, 0));
        Assert.Equal(-0.6, output.Ty, 6);
        Assert.Equal(0.3, output.Tz, 6);
    }

    [Fact]
    public void StoreRoundTripsAndSelectsExecutableProfile()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-profile-test-" + Guid.NewGuid() + ".json");
        try
        {
            var store = new ProfileStore(path);
            var document = new ProfileDocument();
            document.LcdBrightnessPercent = 35;
            document.StartWithWindows = true;
            document.StartMinimizedToTray = true;
            var fusion = document.ForExecutable("Fusion360.exe");
            document.ForExecutable("MitCad.exe").MitCadNavigationMode =
                MitCadNavigationMode.OpenSPMouseBridge;
            fusion.GetOrCreateButton(13).ShortAction =
                new ButtonAction { Kind = ButtonActionKind.AppCommand, Value = "Extrude" };
            store.Save(document);

            var loaded = store.Load();
            Assert.Equal("Autodesk Fusion", loaded.ForExecutable(@"C:\Program Files\Autodesk\Fusion360.exe").Name);
            Assert.Equal("Extrude", loaded.ForExecutable("Fusion360.exe").GetOrCreateButton(13).ShortAction.Value);
            Assert.Equal(35, loaded.LcdBrightnessPercent);
            Assert.True(loaded.StartWithWindows);
            Assert.True(loaded.StartMinimizedToTray);
            Assert.Equal(MitCadNavigationMode.OpenSPMouseBridge,
                loaded.ForExecutable("MitCad.exe").MitCadNavigationMode);
            Assert.True(loaded.ForExecutable("unknown.exe").IsGlobal);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SchemaOneProfileLoadsWithFullBrightnessAndMigratesOnlyWhenSaved()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-profile-v1-" + Guid.NewGuid() + ".json");
        const string versionOne = """{"SchemaVersion":1,"Profiles":[{"Name":"Global","IsGlobal":true}]}""";
        try
        {
            File.WriteAllText(path, versionOne);
            var store = new ProfileStore(path);
            var loaded = store.Load();
            Assert.Equal(ProfileDocument.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.True(loaded.HasUnsavedProfileMigration);
            Assert.Equal(100, loaded.LcdBrightnessPercent);
            Assert.False(loaded.StartWithWindows);
            Assert.False(loaded.StartMinimizedToTray);
            Assert.Equal(versionOne, File.ReadAllText(path));

            loaded.LcdBrightnessPercent = 80;
            store.Save(loaded);
            Assert.Equal(80, store.Load().LcdBrightnessPercent);
            Assert.False(store.Load().HasUnsavedProfileMigration);
            Assert.Contains($"\"SchemaVersion\": {ProfileDocument.CurrentSchemaVersion}",
                File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void LoadRestoresMissingGlobalWithoutChangingSavedApplicationMappings()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-missing-global-" + Guid.NewGuid() + ".json");
        var savedJson = $$"""{"SchemaVersion":{{ProfileDocument.CurrentSchemaVersion}},"Profiles":[{"Name":"My App","Executable":"mycad.exe","Buttons":[{"Key":13,"ShortLabel":"My Custom"}]}]}""";
        try
        {
            File.WriteAllText(path, savedJson);
            var store = new ProfileStore(path);
            var loaded = store.Load();

            Assert.True(loaded.HasUnsavedProfileMigration);
            Assert.Single(loaded.Profiles, profile => profile.IsGlobal);
            Assert.Equal("My Custom", loaded.ForExecutable("mycad.exe").GetOrCreateButton(13).ShortLabel);
            Assert.Equal(savedJson, File.ReadAllText(path));

            store.Save(loaded);
            var reloaded = store.Load();
            Assert.False(reloaded.HasUnsavedProfileMigration);
            Assert.Single(reloaded.Profiles, profile => profile.IsGlobal);
            Assert.Equal("My Custom", reloaded.ForExecutable("mycad.exe").GetOrCreateButton(13).ShortLabel);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void LegacyFileMissingGlobalStillReceivesFusionToolsBeforeGenericKeys()
    {
        var path = Path.Combine(Path.GetTempPath(),
            "openspmouse-legacy-missing-global-" + Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(path, """{"SchemaVersion":3,"Profiles":[]}""");
            var loaded = new ProfileStore(path).Load();
            var fusion = loaded.ForExecutable("Fusion360.exe");

            Assert.Equal("tool:extrude", loaded.ResolveButton(fusion, 14)?.ShortAction.Value);
            Assert.Equal(ButtonActionKind.MouseRightClick,
                loaded.ResolveButton(loaded.GlobalProfile, 14)?.ShortAction.Kind);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SchemaTwoProfilesDefaultToNativeMitCadNavigation()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-profile-v2-" + Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(path,
                """{"SchemaVersion":2,"LcdBrightnessPercent":65,"Profiles":[{"Name":"Global","IsGlobal":true},{"Name":"MitCad","Executable":"MitCad.exe"}]}""");
            var loaded = new ProfileStore(path).Load();
            Assert.Equal(ProfileDocument.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.Equal(65, loaded.LcdBrightnessPercent);
            Assert.Equal(MitCadNavigationMode.NativeDevice,
                loaded.ForExecutable("MitCad.exe").MitCadNavigationMode);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void NewDocumentHasFusionMitCadSolidCraftAndOnshapeStarters()
    {
        var document = new ProfileDocument();
        Assert.Equal(5, document.Profiles.Count);
        var fusion = document.ForExecutable("Fusion360.exe");
        Assert.Equal("Autodesk Fusion", fusion.Name);
        Assert.Equal("SolidCraft", document.ForExecutable("solidcraft.exe").Name);
        Assert.Equal("MitCad", document.ForExecutable("mitcad.exe").Name);
        Assert.Equal("Onshape", document.ForForegroundTarget("chrome.exe", OnshapeDefaults.Origin).Name);
        Assert.Equal("tool:create-sketch", document.ResolveButton(fusion, 13)?.ShortAction.Value);
        Assert.Equal("tool:extrude", document.ResolveButton(fusion, 14)?.ShortAction.Value);
        Assert.Equal("tool:sweep", document.ResolveButton(fusion, 14)?.LongAction.Value);
        Assert.Equal("builtin:fusion-tool-sweep", document.ResolveButton(fusion, 14)?.LongIconPath);
        Assert.Equal("builtin:fusion-tool-extrude", document.ResolveButton(fusion, 14)?.ShortIconPath);
        Assert.Equal("bottom", document.ResolveButton(fusion, 3)?.LongAction.Value);
        Assert.Equal("left", document.ResolveButton(fusion, 5)?.LongAction.Value);
        Assert.Equal("back", document.ResolveButton(fusion, 6)?.LongAction.Value);
        Assert.Equal("L", document.ResolveButton(fusion, 13, "fusion.sketch")?.ShortAction.Value);
        Assert.Equal("P", document.ResolveButton(fusion, 17, "fusion.sketch")?.ShortAction.Value);
        Assert.Equal("builtin:fusion-sketch-project",
            document.ResolveButton(fusion, 17, "fusion.sketch")?.ShortIconPath);
        Assert.Equal(ButtonActionKind.AppCommand,
            document.ResolveButton(fusion, 13, "fusion.unknown")?.ShortAction.Kind);

        fusion.Axes.Ty.Inverted = true;
        Assert.False(document.GlobalProfile.Axes.Ty.Inverted);
    }

    [Fact]
    public void SavedFusionBaseViewRemovalAndCustomizationsSurviveLoad()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-fusion-holds-" + Guid.NewGuid() + ".json");
        try
        {
            var store = new ProfileStore(path);
            var document = new ProfileDocument();
            var fusion = document.ForExecutable("Fusion360.exe");
            fusion.Buttons.RemoveAll(button => button.Key is 3 or 5 or 6);
            // An intentionally removed stock hold must remain inherited/empty.
            fusion.Buttons.Add(new ButtonBinding
            {
                Key = 3, ShortLabel = "Top",
                ShortAction = new ButtonAction { Kind = ButtonActionKind.AppCommand, Value = "top" }
            });
            // A customized Global key and a customized local key must stay as they are.
            document.GlobalProfile.GetOrCreateButton(5).ShortLabel = "My right view";
            fusion.Buttons.Add(new ButtonBinding
            {
                Key = 6, ShortLabel = "My front shortcut",
                ShortAction = new ButtonAction { Kind = ButtonActionKind.Shortcut, Value = "Ctrl+F" }
            });
            store.Save(document);
            var original = File.ReadAllText(path);

            var loaded = store.Load();
            var loadedFusion = loaded.ForExecutable("Fusion360.exe");
            Assert.False(loaded.HasUnsavedProfileMigration);
            Assert.Equal(ButtonActionKind.None, loaded.ResolveButton(loadedFusion, 3)?.LongAction.Kind);
            Assert.Null(loaded.ResolveButton(loadedFusion, 3)?.LongIconPath);
            Assert.DoesNotContain(loadedFusion.Buttons, button => button.Key == 5);
            Assert.Equal("My right view", loaded.ResolveButton(loadedFusion, 5)?.ShortLabel);
            Assert.Equal(ButtonActionKind.None, loaded.ResolveButton(loadedFusion, 5)?.LongAction.Kind);
            Assert.Equal("Ctrl+F", loaded.ResolveButton(loadedFusion, 6)?.ShortAction.Value);
            Assert.Equal(ButtonActionKind.None, loaded.ResolveButton(loadedFusion, 6)?.LongAction.Kind);
            Assert.Equal(original, File.ReadAllText(path));
            store.Save(loaded);
            Assert.False(store.Load().HasUnsavedProfileMigration);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SchemaThreeMigrationPreservesUserMappingsAndExistingMitCadBridge()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-profile-v3-" + Guid.NewGuid() + ".json");
        const string versionThree = """
            {"SchemaVersion":3,"LcdBrightnessPercent":90,"Profiles":[
              {"Name":"Global","IsGlobal":true,"Axes":{"Ty":{"Inverted":true}},
               "Buttons":[{"Key":13,"ShortLabel":"My custom key","ShortAction":{"Kind":"Shortcut","Value":"Ctrl+L"}}]},
              {"Name":"My MitCad","Executable":"MITCAD.EXE","MitCadNavigationMode":"OpenSPMouseBridge","Buttons":[]}
            ]}
            """;
        try
        {
            File.WriteAllText(path, versionThree);
            var store = new ProfileStore(path);
            var loaded = store.Load();
            Assert.Equal(ProfileDocument.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.Equal(90, loaded.LcdBrightnessPercent);
            Assert.Equal("My MitCad", loaded.ForExecutable("mitcad.exe").Name);
            Assert.Equal(MitCadNavigationMode.OpenSPMouseBridge,
                loaded.ForExecutable("mitcad.exe").MitCadNavigationMode);
            Assert.Equal(5, loaded.Profiles.Count);
            Assert.True(loaded.ForExecutable("Fusion360.exe").Axes.Ty.Inverted);
            Assert.Equal("Ctrl+L", loaded.ResolveButton(loaded.ForExecutable("Fusion360.exe"), 13)?.ShortAction.Value);
            Assert.Equal("Ctrl+L", loaded.ResolveButton(loaded.ForExecutable("Fusion360.exe"), 13,
                "fusion.sketch")?.ShortAction.Value);
            Assert.Equal(versionThree, File.ReadAllText(path));

            loaded.AddMissingStarterProfiles();
            Assert.Equal(5, loaded.Profiles.Count);
            store.Save(loaded);
            Assert.Equal(5, store.Load().Profiles.Count);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void MigrationAddsSketchContextWithoutChangingCustomFusionKey()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-profile-fusion-v3-" + Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(path, """
                {"SchemaVersion":3,"Profiles":[
                  {"Name":"Global","IsGlobal":true},
                  {"Name":"My Fusion","Executable":"FUSION360.EXE","Buttons":[
                    {"Key":14,"ShortLabel":"My command","ShortAction":{"Kind":"Shortcut","Value":"Ctrl+M"}}]}
                ]}
                """);
            var loaded = new ProfileStore(path).Load();
            var fusion = loaded.ForExecutable("Fusion360.exe");
            Assert.Equal("My Fusion", fusion.Name);
            Assert.Equal("Ctrl+M", loaded.ResolveButton(fusion, 14)?.ShortAction.Value);
            var sketch = fusion.Contexts.Single(context => context.Id == "fusion.sketch");
            Assert.Equal("fusion.sketch", sketch.Id);
            Assert.DoesNotContain(sketch.Buttons, button => button.Key == 14);
            Assert.Equal("Ctrl+M", loaded.ResolveButton(fusion, 14, "fusion.sketch")?.ShortAction.Value);
            Assert.Equal("L", loaded.ResolveButton(fusion, 13, "fusion.sketch")?.ShortAction.Value);
            Assert.Equal("P", loaded.ResolveButton(fusion, 17, "fusion.sketch")?.ShortAction.Value);
            Assert.Equal(5, loaded.Profiles.Count);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SavedSketchContextRetainsRemovedOverrides()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-fusion-sketch-migration-" + Guid.NewGuid() + ".json");
        try
        {
            var store = new ProfileStore(path);
            var document = new ProfileDocument();
            var fusion = document.ForExecutable("Fusion360.exe");
            var sketch = fusion.Contexts.Single(context => context.Id == "fusion.sketch");
            sketch.Buttons.Single(button => button.Key == 13).ShortAction =
                new ButtonAction { Kind = ButtonActionKind.Shortcut, Value = "Q" };
            sketch.Buttons.RemoveAll(button => button.Key is 14 or 15 or 16);
            fusion.Buttons.Single(button => button.Key == 14).ShortAction =
                new ButtonAction { Kind = ButtonActionKind.Shortcut, Value = "Ctrl+M" };
            document.GlobalProfile.GetOrCreateButton(15).ShortAction =
                new ButtonAction { Kind = ButtonActionKind.Shortcut, Value = "Ctrl+G" };
            store.Save(document);
            var original = File.ReadAllText(path);

            var loaded = store.Load();
            var loadedFusion = loaded.ForExecutable("Fusion360.exe");
            var loadedSketch = loadedFusion.Contexts.Single(context => context.Id == "fusion.sketch");
            Assert.False(loaded.HasUnsavedProfileMigration);
            Assert.Equal("Q", loaded.ResolveButton(loadedFusion, 13, "fusion.sketch")?.ShortAction.Value);
            Assert.DoesNotContain(loadedSketch.Buttons, button => button.Key is 14 or 15);
            Assert.Equal("Ctrl+M", loaded.ResolveButton(loadedFusion, 14, "fusion.sketch")?.ShortAction.Value);
            Assert.DoesNotContain(loadedSketch.Buttons, button => button.Key == 16);
            Assert.Equal("tool:fillet", loaded.ResolveButton(loadedFusion, 16,
                "fusion.sketch")?.ShortAction.Value);
            Assert.Equal("P", loaded.ResolveButton(loadedFusion, 17, "fusion.sketch")?.ShortAction.Value);
            Assert.False(loaded.EnsureFusionSketchContext());
            Assert.Equal(original, File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void NativeMitCadDelegatesAllButtonsEvenWhenStarterMappingsExist()
    {
        var global = ProfileDefinition.CreateGlobal();
        Assert.True(MainWindow.DelegateButtonToNativeMitCad(global, @"C:\Apps\MitCad.exe"));
        Assert.False(MainWindow.DelegateButtonToNativeMitCad(global, @"C:\Apps\Fusion360.exe"));

        var mitCad = new ProfileDefinition { Name = "MitCad", Executable = "MitCad.exe" };
        Assert.True(MainWindow.DelegateButtonToNativeMitCad(mitCad, "MitCad.exe"));
        mitCad.GetOrCreateButton(2).ShortAction = new ButtonAction
            { Kind = ButtonActionKind.AppCommand, Value = "fit" };
        Assert.True(MainWindow.DelegateButtonToNativeMitCad(mitCad, "MitCad.exe"));
        mitCad.MitCadNavigationMode = MitCadNavigationMode.OpenSPMouseBridge;
        Assert.False(MainWindow.DelegateButtonToNativeMitCad(mitCad, "MitCad.exe"));
    }

    [Fact]
    public void ProfileStoreRejectsUnknownMitCadNavigationMode()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-profile-mode-" + Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(path,
                """{"SchemaVersion":3,"Profiles":[{"Name":"Global","IsGlobal":true,"MitCadNavigationMode":999}]}""");
            Assert.Throws<InvalidDataException>(() => new ProfileStore(path).Load());
        }
        finally { File.Delete(path); }
    }

    [Theory]
    [InlineData(-1, 2)]
    [InlineData(101, 2)]
    [InlineData(50, 20)]
    public void ProfileStoreRejectsInvalidBrightnessOrFutureVersion(int brightness, int schemaVersion)
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-profile-invalid-" + Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(path,
                $$"""{"SchemaVersion":{{schemaVersion}},"LcdBrightnessPercent":{{brightness}},"Profiles":[{"Name":"Global","IsGlobal":true}]}""");
            Assert.Throws<InvalidDataException>(() => new ProfileStore(path).Load());
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ApplicationInheritsDefaultPhysicalKeysUntilItOverridesOne()
    {
        var document = new ProfileDocument();
        var application = new ProfileDefinition { Name = "CAD", Executable = "cad.exe" };
        document.Profiles.Add(application);
        Assert.Equal("fit", document.ResolveButton(application, 2)?.ShortAction.Value);
        Assert.Equal(ButtonActionKind.Shortcut, document.ResolveButton(application, 26)?.ShortAction.Kind);
        Assert.Equal(ButtonActionKind.MouseLeftClick, document.ResolveButton(application, 13)?.ShortAction.Kind);
        Assert.Equal("Ctrl+Z", document.ResolveButton(application, 13)?.LongAction.Value);

        application.GetOrCreateButton(2).ShortAction =
            new ButtonAction { Kind = ButtonActionKind.Shortcut, Value = "F" };
        Assert.Equal("F", document.ResolveButton(application, 2)?.ShortAction.Value);
        Assert.Equal("fit", document.ResolveButton(document.GlobalProfile, 2)?.ShortAction.Value);
    }

    [Fact]
    public void PhysicalMenuAndSpeedKeysUseProfileActionsWithinSchemaRange()
    {
        var global = ProfileDefinition.CreateGlobal();
        Assert.Equal(ButtonActionKind.OpenSettings, global.GetOrCreateButton(1).ShortAction.Kind);
        Assert.Equal(ButtonActionKind.IncreaseSensitivity, global.GetOrCreateButton(30).ShortAction.Kind);
        Assert.Equal(ButtonActionKind.DecreaseSensitivity, global.GetOrCreateButton(31).ShortAction.Kind);

        global.Axes.Tx.Sensitivity = 0;
        global.Axes.Ty.Sensitivity = 9.5;
        global.Axes.ScaleSensitivity(1.1);
        Assert.Equal(0, global.Axes.Tx.Sensitivity);
        Assert.Equal(10, global.Axes.Ty.Sensitivity);
        Assert.Equal(1.1, global.Axes.Tz.Sensitivity, 6);
        global.Axes.ScaleSensitivity(1.0 / 1.1);
        Assert.Equal(0, global.Axes.Tx.Sensitivity);
        Assert.InRange(global.Axes.Ty.Sensitivity, 9.09, 9.10);
        global.Axes.Validate();
    }

    [Fact]
    public void XmlPreviewImportsUserMappingWithoutEmbeddedArtwork()
    {
        const string xml = """
            <AppCfg><AppInfo><Signature><Name>Fusion</Name><ExecutableName>Fusion360.exe</ExecutableName></Signature></AppInfo>
              <Devices><Device><Button><Input><ActionID>HIDButton_13</ActionID></Input><Output><ActionID>AppCommand_Extrude</ActionID></Output></Button>
              <Button><Input><ActionID>HIDButton_18</ActionID></Input><Output><ActionID>AppCommand_Fit</ActionID></Output></Button></Device></Devices>
              <ButtonActions><ButtonAction Type="AppCommand"><ID>AppCommand_Extrude</ID><AppCmdID>Extrude</AppCmdID><Name>Extrude</Name><Image><Data>vendor-artwork</Data></Image></ButtonAction>
              <ButtonAction Type="AppCommand"><ID>AppCommand_Fit</ID><AppCmdID>Fit</AppCmdID><Name>Fit view</Name></ButtonAction></ButtonActions>
            </AppCfg>
            """;
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-import-test-" + Guid.NewGuid() + ".xml");
        try
        {
            File.WriteAllText(path, xml);
            var preview = ProfileImportService.Preview(path);
            var binding = Assert.Single(preview.Profile.Buttons);
            Assert.Equal(13, binding.Key);
            Assert.Equal("Extrude", binding.ShortLabel);
            Assert.Equal("Fit view", binding.LongLabel);
            Assert.Equal(ButtonActionKind.None, binding.ShortAction.Kind);
            Assert.Equal("fit", binding.LongAction.Value);
            Assert.Null(binding.ShortIconPath);
            Assert.Equal(1, preview.ImportedActions);
            Assert.Contains(preview.Warnings, w => w.Contains("Extrude", StringComparison.OrdinalIgnoreCase));
            Assert.Contains(preview.Warnings, w => w.Contains("Icons referenced", StringComparison.Ordinal));
            Assert.Equal(xml, File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void XmlPreviewFlagsUnknownActionsForManualMapping()
    {
        const string xml = """
            <AppCfg><AppInfo><Signature><Name>Other</Name><ExecutableName>other.exe</ExecutableName></Signature></AppInfo>
            <Button><Input><ActionID>HIDButton_1</ActionID></Input><Output><ActionID>Vendor_Unknown</ActionID></Output></Button></AppCfg>
            """;
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-import-test-" + Guid.NewGuid() + ".xml");
        try
        {
            File.WriteAllText(path, xml);
            var preview = ProfileImportService.Preview(path);
            Assert.Equal(ButtonActionKind.None, preview.Profile.Buttons[0].ShortAction.Kind);
            Assert.Contains(preview.Warnings, w => w.Contains("manual remapping", StringComparison.OrdinalIgnoreCase));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void XmlPreviewIdentifiesNumberedHoldAsThePhysicalKeysLongAction()
    {
        const string xml = """
            <AppCfg><AppInfo><Signature><Name>Fusion</Name><ExecutableName>Fusion360.exe</ExecutableName></Signature></AppInfo>
              <Button><Input><ActionID>HIDButton_14</ActionID></Input><Output><ActionID>AppCommand_Top</ActionID></Output></Button>
              <Button><Input><ActionID>HIDButton_19</ActionID></Input><Output><ActionID>Vendor_Unknown</ActionID></Output></Button>
              <ButtonActions><ButtonAction Type="AppCommand"><ID>AppCommand_Top</ID><AppCmdID>Top</AppCmdID><Name>Top</Name></ButtonAction></ButtonActions>
            </AppCfg>
            """;
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-import-test-" + Guid.NewGuid() + ".xml");
        try
        {
            File.WriteAllText(path, xml);
            var preview = ProfileImportService.Preview(path);
            var physicalKey = Assert.Single(preview.Profile.Buttons);
            Assert.Equal(14, physicalKey.Key);
            Assert.Equal("top", physicalKey.ShortAction.Value);
            Assert.Equal("Vendor_Unknown", physicalKey.LongLabel);
            Assert.Equal(ButtonActionKind.None, physicalKey.LongAction.Kind);
            Assert.Equal(1, preview.ImportedActions);
            Assert.Contains(preview.Warnings, warning =>
                warning.Contains("Button 14 hold (HID 19)", StringComparison.Ordinal));
            Assert.Equal(xml, File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }
}
