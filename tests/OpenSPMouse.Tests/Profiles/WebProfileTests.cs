using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Profiles;

public sealed class WebProfileTests
{
    // A separate origin keeps these generic site-matching tests independent of
    // the shipped Onshape starter profile.
    private const string TestOrigin = "https://cad.example.test";

    [Fact]
    public void WebsiteProfileRequiresVerifiedOriginAndSupportedForegroundBrowser()
    {
        var document = new ProfileDocument();
        var website = AddWebsite(document, "Onshape", TestOrigin);

        Assert.Same(website, document.ForForegroundTarget(
            @"C:\Program Files\Google\Chrome\Application\chrome.exe", TestOrigin));
        Assert.Same(website, document.ForForegroundTarget("msedge.exe", TestOrigin));
        Assert.Same(website, document.ForForegroundTarget("chrome.exe", "https://CAD.EXAMPLE.TEST"));
        Assert.Same(document.GlobalProfile, document.ForExecutable("chrome.exe"));
        Assert.Same(document.GlobalProfile, document.ForForegroundTarget("chrome.exe", null));
        Assert.Same(document.GlobalProfile, document.ForForegroundTarget("chrome.exe", ""));
        Assert.Same(document.GlobalProfile, document.ForForegroundTarget("firefox.exe", TestOrigin));
        Assert.Same(document.GlobalProfile, document.ForForegroundTarget("notchrome.exe", TestOrigin));
        Assert.Same(document.GlobalProfile, document.ForForegroundTarget("chrome.exe", "https://example.com"));
        Assert.Same(document.GlobalProfile, document.ForForegroundTarget(
            "chrome.exe", "https://cad.onshape.com.evil.example"));
    }

    [Fact]
    public void WebsiteSpecificityWinsOverBrowserExecutableWithoutCapturingOtherTabs()
    {
        var document = new ProfileDocument();
        var browser = new ProfileDefinition { Name = "Chrome", Executable = "chrome.exe" };
        document.Profiles.Add(browser);
        var anyBrowser = AddWebsite(document, "Any browser", TestOrigin);
        var chrome = AddWebsite(document, "Chrome Onshape", TestOrigin, "chrome.exe");
        var exact = AddWebsite(document, "Specific Chrome", TestOrigin,
            @"C:\Program Files\Google\Chrome\Application\chrome.exe");

        Assert.Same(exact, document.ForForegroundTarget(
            @"C:\Program Files\Google\Chrome\Application\chrome.exe", TestOrigin));
        Assert.Same(chrome, document.ForForegroundTarget(
            @"D:\Chrome\chrome.exe", TestOrigin));
        Assert.Same(anyBrowser, document.ForForegroundTarget("msedge.exe", TestOrigin));
        Assert.Same(browser, document.ForForegroundTarget("chrome.exe", null));
        Assert.Same(browser, document.ForForegroundTarget("chrome.exe", "https://example.com"));
    }

    [Theory]
    [InlineData("http://cad.onshape.com")]
    [InlineData("https://cad.onshape.com/")]
    [InlineData("https://cad.onshape.com/document")]
    [InlineData("https://cad.onshape.com?active=true")]
    [InlineData("https://cad.onshape.com#fragment")]
    [InlineData("https://person@cad.onshape.com")]
    [InlineData(" https://cad.onshape.com")]
    [InlineData("https://cad.onshape.com:443")]
    public void NoncanonicalWebsiteOriginsAreRejected(string origin)
    {
        var document = new ProfileDocument();
        AddWebsite(document, "Invalid", origin);
        Assert.Throws<InvalidDataException>(document.Validate);

        document.Profiles.RemoveAt(document.Profiles.Count - 1);
        AddWebsite(document, "Valid", TestOrigin);
        Assert.Same(document.GlobalProfile, document.ForForegroundTarget("chrome.exe", origin));
    }

    [Fact]
    public void WebsiteProfilesCannotTargetGlobalOrNonbrowserExecutables()
    {
        var document = new ProfileDocument();
        document.GlobalProfile.WebOrigin = TestOrigin;
        Assert.Throws<InvalidDataException>(document.Validate);
        document.GlobalProfile.WebOrigin = null;

        AddWebsite(document, "Unsupported", TestOrigin, "fusion360.exe");
        Assert.Throws<InvalidDataException>(document.Validate);
    }

    [Fact]
    public void WebsiteProfileCanBeSavedWithoutChangingExecutableProfiles()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-website-" + Guid.NewGuid() + ".json");
        try
        {
            var store = new ProfileStore(path);
            var document = new ProfileDocument();
            document.Profiles.Add(new ProfileDefinition
                { Name = "Chrome", Executable = "chrome.exe" });
            AddWebsite(document, "Onshape", TestOrigin);
            store.Save(document);

            var loaded = store.Load();
            Assert.Equal(ProfileDocument.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.Equal("Onshape", loaded.ForForegroundTarget("chrome.exe", TestOrigin).Name);
            Assert.Equal("Chrome", loaded.ForExecutable("chrome.exe").Name);
            Assert.DoesNotContain("\"WebOrigin\": null", File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    [Fact]
    public void SchemaSixteenExecutableProfileMigratesWithoutAcquiringWebTarget()
    {
        var path = Path.Combine(Path.GetTempPath(), "openspmouse-schema16-" + Guid.NewGuid() + ".json");
        const string oldFile = """{"SchemaVersion":16,"Profiles":[{"Name":"Global","IsGlobal":true},{"Name":"Chrome","Executable":"chrome.exe"}]}""";
        try
        {
            File.WriteAllText(path, oldFile);
            var loaded = new ProfileStore(path).Load();
            Assert.Equal(ProfileDocument.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.True(loaded.HasUnsavedProfileMigration);
            Assert.Equal("Chrome", loaded.ForForegroundTarget("chrome.exe", TestOrigin).Name);
            Assert.Equal(oldFile, File.ReadAllText(path));
        }
        finally { File.Delete(path); }
    }

    private static ProfileDefinition AddWebsite(ProfileDocument document, string name,
        string origin, string executable = "")
    {
        var profile = new ProfileDefinition
            { Name = name, Executable = executable, WebOrigin = origin };
        document.Profiles.Add(profile);
        return profile;
    }
}
