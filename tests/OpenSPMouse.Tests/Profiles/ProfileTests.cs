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
            document.Profiles.Add(new ProfileDefinition { Name = "Fusion", Executable = "Fusion360.exe" });
            document.Profiles.Add(new ProfileDefinition
            {
                Name = "MitCad", Executable = "MitCad.exe",
                MitCadNavigationMode = MitCadNavigationMode.OpenSPMouseBridge
            });
            document.Profiles[1].GetOrCreateButton(13).ShortAction =
                new ButtonAction { Kind = ButtonActionKind.AppCommand, Value = "Extrude" };
            store.Save(document);

            var loaded = store.Load();
            Assert.Equal("Fusion", loaded.ForExecutable(@"C:\Program Files\Autodesk\Fusion360.exe").Name);
            Assert.Equal(ButtonActionKind.AppCommand, loaded.Profiles[1].Buttons[0].ShortAction.Kind);
            Assert.Equal(35, loaded.LcdBrightnessPercent);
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
            Assert.Equal(100, loaded.LcdBrightnessPercent);
            Assert.Equal(versionOne, File.ReadAllText(path));

            loaded.LcdBrightnessPercent = 80;
            store.Save(loaded);
            Assert.Equal(80, store.Load().LcdBrightnessPercent);
            Assert.Contains("\"SchemaVersion\": 3", File.ReadAllText(path));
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
    public void NativeMitCadDelegatesInheritedButtonsButRunsExplicitAppOverrides()
    {
        var global = ProfileDefinition.CreateGlobal();
        Assert.True(MainWindow.DelegateButtonToNativeMitCad(global, @"C:\Apps\MitCad.exe", 2));
        Assert.False(MainWindow.DelegateButtonToNativeMitCad(global, @"C:\Apps\Fusion360.exe", 2));

        var mitCad = new ProfileDefinition { Name = "MitCad", Executable = "MitCad.exe" };
        Assert.True(MainWindow.DelegateButtonToNativeMitCad(mitCad, "MitCad.exe", 2));
        mitCad.GetOrCreateButton(2).ShortAction = new ButtonAction
            { Kind = ButtonActionKind.AppCommand, Value = "fit" };
        Assert.False(MainWindow.DelegateButtonToNativeMitCad(mitCad, "MitCad.exe", 2));
        Assert.True(MainWindow.DelegateButtonToNativeMitCad(mitCad, "MitCad.exe", 3));
        mitCad.MitCadNavigationMode = MitCadNavigationMode.OpenSPMouseBridge;
        Assert.False(MainWindow.DelegateButtonToNativeMitCad(mitCad, "MitCad.exe", 3));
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
    [InlineData(50, 4)]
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
        Assert.Null(document.ResolveButton(application, 13));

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
}
