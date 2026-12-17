using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Profiles;

public sealed class OnshapeStarterProfileTests
{
    [Fact]
    public void StarterMatchesOnlyAVerifiedActiveOnshapeBrowserTab()
    {
        var document = new ProfileDocument();
        var starter = document.Profiles.Single(p => p.WebOrigin == OnshapeDefaults.Origin);

        Assert.Equal("Onshape", starter.Name);
        Assert.Empty(starter.Executable);
        Assert.Same(starter, document.ForForegroundTarget("chrome.exe", OnshapeDefaults.Origin));
        Assert.Same(starter, document.ForForegroundTarget("msedge.exe", OnshapeDefaults.Origin));
        Assert.Same(document.GlobalProfile, document.ForExecutable("chrome.exe"));
        Assert.Same(document.GlobalProfile, document.ForForegroundTarget("chrome.exe", null));
        Assert.Same(document.GlobalProfile, document.ForForegroundTarget("chrome.exe", "https://example.com"));
        Assert.Same(document.GlobalProfile, document.ForForegroundTarget("firefox.exe", OnshapeDefaults.Origin));
        document.Validate();
    }

    [Fact]
    public void NumberedKeysHavePublishedPartStudioAndGeneralShortcutsWithOriginalIcons()
    {
        var document = new ProfileDocument();
        var starter = document.ForForegroundTarget("chrome.exe", OnshapeDefaults.Origin);
        string[] taps = ["Shift+S", "Shift+E", "Shift+W", "Shift+F", "Alt+C"];
        string[] holds = ["Ctrl+Z", "Ctrl+Y", "Ctrl+C", "Ctrl+V", "S"];
        string[] tapIcons =
        [
            "builtin:fusion-tool-create-sketch", "builtin:fusion-tool-extrude",
            "builtin:fusion-tool-revolve", "builtin:fusion-tool-fillet", "builtin:onshape-search"
        ];
        string[] holdIcons =
        [
            "builtin:generic-undo", "builtin:generic-redo", "builtin:generic-copy",
            "builtin:generic-paste", "builtin:onshape-toolbar"
        ];

        for (var i = 0; i < 5; i++)
        {
            var binding = document.ResolveButton(starter, i + 13)!;
            Assert.Equal(ButtonActionKind.Shortcut, binding.ShortAction.Kind);
            Assert.Equal(ButtonActionKind.Shortcut, binding.LongAction.Kind);
            Assert.Equal(taps[i], binding.ShortAction.Value);
            Assert.Equal(holds[i], binding.LongAction.Value);
            Assert.Equal(tapIcons[i], binding.ShortIconPath);
            Assert.Equal(holdIcons[i], binding.LongIconPath);
            Assert.False(string.IsNullOrWhiteSpace(binding.ShortLabel));
            Assert.False(string.IsNullOrWhiteSpace(binding.LongLabel));
        }
    }

    [Fact]
    public void DedicatedViewsUsePublishedShortcutsAndRollDoesNotInheritCadCommand()
    {
        var document = new ProfileDocument();
        var starter = document.ForForegroundTarget("chrome.exe", OnshapeDefaults.Origin);
        var expectedTaps = new Dictionary<int, string>
        {
            [2] = "F", [3] = "Shift+5", [4] = "Shift+3", [5] = "Shift+4",
            [6] = "Shift+1", [7] = "Shift+6", [8] = "Shift+2",
            [11] = "Shift+7", [12] = "Shift+7"
        };
        foreach (var (key, chord) in expectedTaps)
        {
            var binding = document.ResolveButton(starter, key)!;
            Assert.Equal(ButtonActionKind.Shortcut, binding.ShortAction.Kind);
            Assert.Equal(chord, binding.ShortAction.Value);
        }
        Assert.Equal("Shift+6", document.ResolveButton(starter, 3)?.LongAction.Value);
        Assert.Equal("Shift+3", document.ResolveButton(starter, 5)?.LongAction.Value);
        Assert.Equal("Shift+2", document.ResolveButton(starter, 6)?.LongAction.Value);
        foreach (var rollKey in new[] { 9, 10 })
        {
            Assert.Equal(ButtonActionKind.None, document.ResolveButton(starter, rollKey)?.ShortAction.Kind);
            Assert.Equal(ButtonActionKind.None, document.ResolveButton(starter, rollKey)?.LongAction.Kind);
        }
        Assert.Equal(ButtonActionKind.Shortcut, document.ResolveButton(starter, 23)?.ShortAction.Kind);
    }

    [Fact]
    public void SchemaSeventeenMigrationAddsStarterWithoutChangingPersonalMappings()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-onshape-" + Guid.NewGuid() + ".json");
        const string old = """
            {"SchemaVersion":17,"LcdBrightnessPercent":92,"Profiles":[
              {"Name":"Global","IsGlobal":true,"Buttons":[{"Key":13,"ShortLabel":"Personal mouse"}]},
              {"Name":"My CAD","Executable":"mycad.exe","Buttons":[{"Key":14,"ShortLabel":"My extrude"}]}
            ]}
            """;
        try
        {
            File.WriteAllText(path, old);
            var store = new ProfileStore(path);
            var migrated = store.Load();
            Assert.Equal(ProfileDocument.CurrentSchemaVersion, migrated.SchemaVersion);
            Assert.True(migrated.HasUnsavedProfileMigration);
            Assert.Equal(92, migrated.LcdBrightnessPercent);
            Assert.Equal("Personal mouse", migrated.GlobalProfile.GetOrCreateButton(13).ShortLabel);
            Assert.Equal("My extrude", migrated.ForExecutable("mycad.exe").GetOrCreateButton(14).ShortLabel);
            Assert.Single(migrated.Profiles, p => p.WebOrigin == OnshapeDefaults.Origin);
            Assert.Equal(old, File.ReadAllText(path));

            store.Save(migrated);
            var reloaded = store.Load();
            Assert.Single(reloaded.Profiles, p => p.WebOrigin == OnshapeDefaults.Origin);
            Assert.False(reloaded.HasUnsavedProfileMigration);
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void ExistingSiteProfileAndItsEditsAreNotReplacedByMigration()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-onshape-edit-" + Guid.NewGuid() + ".json");
        const string old = """
            {"SchemaVersion":17,"Profiles":[
              {"Name":"Global","IsGlobal":true},
              {"Name":"My Onshape","WebOrigin":"https://cad.onshape.com","Buttons":[
                {"Key":13,"ShortLabel":"My sketch","ShortAction":{"Kind":"Shortcut","Value":"Ctrl+J"}}]}
            ]}
            """;
        try
        {
            File.WriteAllText(path, old);
            var migrated = new ProfileStore(path).Load();
            var site = migrated.ForForegroundTarget("chrome.exe", OnshapeDefaults.Origin);
            Assert.Equal("My Onshape", site.Name);
            var binding = Assert.Single(site.Buttons, button => button.Key == 13);
            Assert.Equal("My sketch", binding.ShortLabel);
            Assert.Equal("Ctrl+J", binding.ShortAction.Value);
            Assert.Single(migrated.Profiles, p => p.WebOrigin == OnshapeDefaults.Origin);
        }
        finally { File.Delete(path); }
    }
}
