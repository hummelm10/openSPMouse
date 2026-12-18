using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Profiles;

public sealed class OnshapeStarterProfileTests
{
    [Fact]
    public void ManualPagesHaveDistinctDocumentedShortcutsAndDrawingDisablesThreeDViews()
    {
        var document = new ProfileDocument();
        var profile = document.ForForegroundTarget("chrome.exe", OnshapeDefaults.Origin);
        Assert.Equal([OnshapeDefaults.AssemblyContextId, OnshapeDefaults.DrawingContextId],
            profile.Contexts.Select(context => context.Id));
        Assert.Equal("", document.ActiveContextFor(profile, "some.untrusted.tab"));
        Assert.Equal("Shift+S", document.ResolveButton(profile, 13)?.ShortAction.Value);

        Assert.True(document.SelectOnshapeContext(profile, OnshapeDefaults.AssemblyContextId));
        Assert.Equal(OnshapeDefaults.AssemblyContextId,
            document.ActiveContextFor(profile, "some.untrusted.tab"));
        string[] assemblyTaps = ["I", "M", "J", "Shift+S", "Ctrl+Z"];
        string[] assemblyHolds = ["Alt+C", "Ctrl+M", "H", "S", "Ctrl+Y"];
        for (var index = 0; index < 5; index++)
        {
            var binding = document.ResolveButton(profile, index + 13,
                OnshapeDefaults.AssemblyContextId)!;
            Assert.Equal(assemblyTaps[index], binding.ShortAction.Value);
            Assert.Equal(assemblyHolds[index], binding.LongAction.Value);
            Assert.StartsWith("builtin:", binding.ShortIconPath);
            Assert.StartsWith("builtin:", binding.LongIconPath);
        }

        Assert.True(document.SelectOnshapeContext(profile, OnshapeDefaults.DrawingContextId));
        string[] drawingTaps = ["N", "D", "P", "PageUp", "PageDown"];
        string[] drawingHolds = ["Shift+D", "Shift+R", "Ctrl+Q", "Home", "End"];
        for (var index = 0; index < 5; index++)
        {
            var binding = document.ResolveButton(profile, index + 13,
                OnshapeDefaults.DrawingContextId)!;
            Assert.Equal(drawingTaps[index], binding.ShortAction.Value);
            Assert.Equal(drawingHolds[index], binding.LongAction.Value);
            Assert.StartsWith("builtin:", binding.ShortIconPath);
            Assert.StartsWith("builtin:", binding.LongIconPath);
        }
        foreach (var key in new[] { 2, 3, 4, 5, 6, 7, 8, 11, 12 })
            Assert.Equal(ButtonActionKind.None,
                document.ResolveButton(profile, key,
                    OnshapeDefaults.DrawingContextId)?.ShortAction.Kind);
        Assert.Throws<ArgumentException>(() =>
            document.SelectOnshapeContext(profile, "onshape.unknown"));
        Assert.Equal(OnshapeDefaults.DrawingContextId, profile.ManualContextId);
        Assert.Equal("fusion.sketch", document.ActiveContextFor(
            document.ForExecutable("Fusion360.exe"), "fusion.sketch"));
        document.Validate();
    }

    [Fact]
    public void SavedBrowserPageOverridesManualPageAndUnlabeledTabsFallBackToIt()
    {
        var document = new ProfileDocument();
        var onshape = document.ForForegroundTarget("chrome.exe", OnshapeDefaults.Origin);
        Assert.True(document.SelectOnshapeContext(onshape, OnshapeDefaults.DrawingContextId));

        Assert.Equal(string.Empty,
            document.ActiveContextFor(onshape, null, "part-studio"));
        Assert.Equal(OnshapeDefaults.AssemblyContextId,
            document.ActiveContextFor(onshape, null, "assembly"));
        Assert.Equal(OnshapeDefaults.DrawingContextId,
            document.ActiveContextFor(onshape, null, "drawing"));
        Assert.Equal(OnshapeDefaults.DrawingContextId,
            document.ActiveContextFor(onshape, null, null));
        Assert.Equal(OnshapeDefaults.DrawingContextId,
            document.ActiveContextFor(onshape, null, "unknown"));
        Assert.Equal("fusion.sketch", document.ActiveContextFor(
            document.ForExecutable("Fusion360.exe"), "fusion.sketch", "assembly"));
    }

    [Fact]
    public void SchemaEighteenAddsMissingOnshapePagesWithoutReplacingPersonalBindings()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-onshape-pages-" + Guid.NewGuid() + ".json");
        const string old = """
            {"SchemaVersion":18,"Profiles":[
              {"Name":"Global","IsGlobal":true},
              {"Name":"My Onshape","WebOrigin":"https://cad.onshape.com",
               "Buttons":[{"Key":13,"ShortLabel":"Personal sketch","ShortAction":{"Kind":"Shortcut","Value":"Ctrl+J"}}],
               "Contexts":[{"Id":"onshape.assembly","Name":"My Assembly","Buttons":[
                  {"Key":13,"ShortLabel":"Personal insert","ShortAction":{"Kind":"Shortcut","Value":"Ctrl+I"}}]}]}
            ]}
            """;
        try
        {
            File.WriteAllText(path, old);
            var store = new ProfileStore(path);
            var migrated = store.Load();
            var site = migrated.ForForegroundTarget("chrome.exe", OnshapeDefaults.Origin);
            Assert.True(migrated.HasUnsavedProfileMigration);
            Assert.Equal("Personal sketch", site.GetOrCreateButton(13).ShortLabel);
            Assert.Equal("My Assembly", site.Contexts.Single(context =>
                context.Id == OnshapeDefaults.AssemblyContextId).Name);
            Assert.Equal("Personal insert", migrated.ResolveButton(site, 13,
                OnshapeDefaults.AssemblyContextId)?.ShortLabel);
            Assert.Contains(site.Contexts, context =>
                context.Id == OnshapeDefaults.DrawingContextId);
            Assert.Equal(old, File.ReadAllText(path));

            Assert.True(migrated.SelectOnshapeContext(site,
                OnshapeDefaults.DrawingContextId));
            store.Save(migrated);
            var reloaded = store.Load();
            Assert.Equal(OnshapeDefaults.DrawingContextId,
                reloaded.ForForegroundTarget("chrome.exe", OnshapeDefaults.Origin)
                    .ManualContextId);
            Assert.False(reloaded.HasUnsavedProfileMigration);
        }
        finally { File.Delete(path); }
    }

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
