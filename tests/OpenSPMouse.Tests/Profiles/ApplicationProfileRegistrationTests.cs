using OpenSPMouse.App;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Profiles;

public sealed class ApplicationProfileRegistrationTests
{
    [Fact]
    public void SameNamedExecutablesInDifferentFoldersGetSeparateProfiles()
    {
        var document = new ProfileDocument();
        var catchAll = new ProfileDefinition { Name = "All Render", Executable = "render.exe" };
        document.Profiles.Add(catchAll);
        const string firstPath = @"C:\Tools\First\render.exe";
        const string secondPath = @"C:\Tools\Second\render.exe";

        var first = ApplicationProfileRegistration.AddOrSelect(document, firstPath, "First Render");
        var second = ApplicationProfileRegistration.AddOrSelect(document, secondPath, "Second Render");
        var repeated = ApplicationProfileRegistration.AddOrSelect(document, firstPath, "Ignored name");

        Assert.True(first.Added);
        Assert.True(second.Added);
        Assert.False(repeated.Added);
        Assert.Equal(firstPath, first.Profile.Executable);
        Assert.Equal(secondPath, second.Profile.Executable);
        Assert.Same(first.Profile, repeated.Profile);
        Assert.Same(first.Profile, document.ForExecutable(firstPath));
        Assert.Same(second.Profile, document.ForExecutable(secondPath));
        Assert.Same(catchAll, document.ForExecutable(@"C:\Tools\Third\render.exe"));
    }

    [Fact]
    public void StockFusionProfileIsAvailableWithoutItsExecutableOrAddIn()
    {
        var document = new ProfileDocument();
        const string absentPath = @"C:\NotInstalled\Autodesk\Fusion360.exe";
        var stock = document.ForExecutable(absentPath);

        var result = ApplicationProfileRegistration.AddOrSelect(document, absentPath,
            "Another Fusion name");

        Assert.Equal("Autodesk Fusion", stock.Name);
        Assert.Same(stock, result.Profile);
        Assert.False(result.Added);
        Assert.Single(document.Profiles, profile =>
            string.Equals(profile.Executable, "Fusion360.exe", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void MissingCadExecutablesDoNotPreventStockProfilesOrGlobalFallback()
    {
        var document = new ProfileDocument();

        Assert.Equal("MitCad", document.ForExecutable(@"C:\NoApp\mitcad.exe").Name);
        Assert.Equal("SolidCraft", document.ForExecutable(@"C:\NoApp\solidcraft.exe").Name);
        Assert.Same(document.GlobalProfile, document.ForExecutable(@"C:\NoApp\othercad.exe"));
    }

    [Fact]
    public void FutureApplicationCanBeRegisteredByExecutableNameBeforeInstallation()
    {
        var document = new ProfileDocument();

        var result = ApplicationProfileRegistration.AddOrSelect(document, " FutureCad.exe ", "Future CAD");

        Assert.True(result.Added);
        Assert.Equal("FutureCad.exe", result.Profile.Executable);
        Assert.Same(result.Profile, document.ForExecutable(@"C:\Programs\FutureCad\FutureCad.exe"));
        Assert.Same(document.GlobalProfile, document.ForExecutable(@"C:\Programs\FutureCad\another.exe"));
    }

    [Theory]
    [InlineData("FutureCad")]
    [InlineData(".exe")]
    [InlineData("FutureCad?.exe")]
    [InlineData(@"relative\FutureCad.exe")]
    public void InvalidTypedExecutableNameIsRejected(string executable)
    {
        Assert.Throws<ArgumentException>(() =>
            ApplicationProfileRegistration.NormalizeExecutable(executable));
    }
}
