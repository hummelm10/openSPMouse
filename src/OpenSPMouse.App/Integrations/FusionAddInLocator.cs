using System.IO;

namespace OpenSPMouse.App.Integrations;

internal enum FusionAddInPresence
{
    NotFoundInDefaultLocations,
    IncompleteInDefaultLocation,
    CompleteInDefaultLocation
}

internal readonly record struct FusionAddInInspection(
    FusionAddInPresence Presence, string? Directory);

/// <summary>
/// Checks Fusion's standard current-user AddIns folders. Fusion can also load
/// an add-in from a custom path, so absence here does not prove it is absent.
/// </summary>
internal static class FusionAddInLocator
{
    internal static bool IsInstalledInDefaultLocations(string? roamingAppDataPath = null) =>
        Inspect(roamingAppDataPath).Presence == FusionAddInPresence.CompleteInDefaultLocation;

    internal static FusionAddInInspection Inspect(string? roamingAppDataPath = null)
    {
        var root = roamingAppDataPath ??
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
        if (string.IsNullOrWhiteSpace(root))
            return new FusionAddInInspection(FusionAddInPresence.NotFoundInDefaultLocations, null);

        string? incompletePath = null;
        foreach (var productFolder in new[] { "Autodesk Fusion", "Autodesk Fusion 360" })
        {
            var directory = Path.Combine(root, "Autodesk", productFolder,
                "API", "AddIns", "OpenSPMouseFusion");
            if (!System.IO.Directory.Exists(directory)) continue;
            if (File.Exists(Path.Combine(directory, "OpenSPMouseFusion.manifest")) &&
                File.Exists(Path.Combine(directory, "OpenSPMouseFusion.py")) &&
                File.Exists(Path.Combine(directory, "camera_math.py")))
                return new FusionAddInInspection(FusionAddInPresence.CompleteInDefaultLocation,
                    directory);
            incompletePath ??= directory;
        }

        return incompletePath is not null
            ? new FusionAddInInspection(FusionAddInPresence.IncompleteInDefaultLocation,
                incompletePath)
            : new FusionAddInInspection(FusionAddInPresence.NotFoundInDefaultLocations, null);
    }
}
