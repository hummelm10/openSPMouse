using OpenSPMouse.App.Integrations;

namespace OpenSPMouse.Tests.Integrations;

public sealed class FusionAddInLocatorTests
{
    [Theory]
    [InlineData("Autodesk Fusion")]
    [InlineData("Autodesk Fusion 360")]
    public void FindsCompleteAddInInEitherStandardFolder(string productFolder)
    {
        using var folders = new TemporaryAppData();
        var addIn = folders.AddInDirectory(productFolder);
        File.WriteAllText(Path.Combine(addIn, "OpenSPMouseFusion.manifest"), "{}");
        File.WriteAllText(Path.Combine(addIn, "OpenSPMouseFusion.py"), "# test");
        File.WriteAllText(Path.Combine(addIn, "camera_math.py"), "# test");

        var result = FusionAddInLocator.Inspect(folders.Root);

        Assert.Equal(FusionAddInPresence.CompleteInDefaultLocation, result.Presence);
        Assert.Equal(addIn, result.Directory);
        Assert.True(FusionAddInLocator.IsInstalledInDefaultLocations(folders.Root));
    }

    [Fact]
    public void FilesSplitAcrossFoldersDoNotCountAsInstalled()
    {
        using var folders = new TemporaryAppData();
        File.WriteAllText(Path.Combine(folders.AddInDirectory("Autodesk Fusion"),
            "OpenSPMouseFusion.manifest"), "{}");
        File.WriteAllText(Path.Combine(folders.AddInDirectory("Autodesk Fusion 360"),
            "OpenSPMouseFusion.py"), "# test");

        var result = FusionAddInLocator.Inspect(folders.Root);

        Assert.Equal(FusionAddInPresence.IncompleteInDefaultLocation, result.Presence);
        Assert.False(FusionAddInLocator.IsInstalledInDefaultLocations(folders.Root));
    }

    [Fact]
    public void MissingCameraModuleIsIncomplete()
    {
        using var folders = new TemporaryAppData();
        var addIn = folders.AddInDirectory("Autodesk Fusion");
        File.WriteAllText(Path.Combine(addIn, "OpenSPMouseFusion.manifest"), "{}");
        File.WriteAllText(Path.Combine(addIn, "OpenSPMouseFusion.py"), "# test");

        Assert.Equal(FusionAddInPresence.IncompleteInDefaultLocation,
            FusionAddInLocator.Inspect(folders.Root).Presence);
    }

    [Fact]
    public void CompleteLegacyCopyWinsOverIncompleteModernCopy()
    {
        using var folders = new TemporaryAppData();
        File.WriteAllText(Path.Combine(folders.AddInDirectory("Autodesk Fusion"),
            "OpenSPMouseFusion.manifest"), "{}");
        var legacy = folders.AddInDirectory("Autodesk Fusion 360");
        File.WriteAllText(Path.Combine(legacy, "OpenSPMouseFusion.manifest"), "{}");
        File.WriteAllText(Path.Combine(legacy, "OpenSPMouseFusion.py"), "# test");
        File.WriteAllText(Path.Combine(legacy, "camera_math.py"), "# test");

        var result = FusionAddInLocator.Inspect(folders.Root);

        Assert.Equal(FusionAddInPresence.CompleteInDefaultLocation, result.Presence);
        Assert.Equal(legacy, result.Directory);
    }

    [Fact]
    public void NoStandardFolderIsReportedAsUnknownRatherThanMissingEverywhere()
    {
        using var folders = new TemporaryAppData();

        var result = FusionAddInLocator.Inspect(folders.Root);

        Assert.Equal(FusionAddInPresence.NotFoundInDefaultLocations, result.Presence);
        Assert.Null(result.Directory);
        Assert.False(FusionAddInLocator.IsInstalledInDefaultLocations(folders.Root));
    }

    private sealed class TemporaryAppData : IDisposable
    {
        private static readonly string Parent = Path.Combine(Path.GetTempPath(),
            "OpenSPMouse-FusionAddInLocatorTests");
        internal string Root { get; } = Path.Combine(Parent, Guid.NewGuid().ToString("N"));

        internal TemporaryAppData() => System.IO.Directory.CreateDirectory(Root);

        internal string AddInDirectory(string productFolder)
        {
            var path = Path.Combine(Root, "Autodesk", productFolder, "API", "AddIns",
                "OpenSPMouseFusion");
            System.IO.Directory.CreateDirectory(path);
            return path;
        }

        public void Dispose()
        {
            var absoluteRoot = Path.GetFullPath(Root);
            var absoluteParent = Path.GetFullPath(Parent).TrimEnd(Path.DirectorySeparatorChar) +
                Path.DirectorySeparatorChar;
            if (absoluteRoot.StartsWith(absoluteParent, StringComparison.OrdinalIgnoreCase) &&
                System.IO.Directory.Exists(absoluteRoot))
                System.IO.Directory.Delete(absoluteRoot, recursive: true);
        }
    }
}
