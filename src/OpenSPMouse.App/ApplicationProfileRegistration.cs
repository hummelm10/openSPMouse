using System.IO;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.App;

/// <summary>Registers user profiles by path while retaining bundled basename profiles.</summary>
internal static class ApplicationProfileRegistration
{
    internal static (ProfileDefinition Profile, bool Added) AddOrSelect(ProfileDocument document,
        string executablePathOrName, string displayName)
    {
        if (string.IsNullOrWhiteSpace(executablePathOrName) ||
            string.IsNullOrWhiteSpace(displayName))
            throw new ArgumentException("Choose an executable and a profile name.");
        var executable = NormalizeExecutable(executablePathOrName);
        var fileName = Path.GetFileName(executable);

        var existing = document.Profiles.FirstOrDefault(profile => !profile.IsGlobal &&
            string.Equals(profile.Executable, executable, StringComparison.OrdinalIgnoreCase));
        if (existing is not null) return (existing, false);

        // Bundled profiles intentionally cover every install path of their app.
        // A running process with an inaccessible path also uses a basename.
        var bundledName = new ProfileDocument().Profiles.Any(profile => !profile.IsGlobal &&
            string.Equals(profile.Executable, fileName, StringComparison.OrdinalIgnoreCase));
        if (bundledName || !Path.IsPathFullyQualified(executable))
        {
            existing = document.Profiles.FirstOrDefault(profile => !profile.IsGlobal &&
                string.Equals(profile.Executable, fileName, StringComparison.OrdinalIgnoreCase));
            if (existing is not null) return (existing, false);
        }

        var created = new ProfileDefinition
        {
            Name = displayName.Trim(),
            Executable = executable
        };
        document.Profiles.Add(created);
        return (created, true);
    }

    /// <summary>Accept an absolute executable path or a bare name for an app installed later.</summary>
    internal static string NormalizeExecutable(string pathOrName)
    {
        var value = pathOrName.Trim();
        var fullPath = Path.IsPathFullyQualified(value);
        if (!fullPath && (value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
                          value.Contains(Path.DirectorySeparatorChar) ||
                          value.Contains(Path.AltDirectorySeparatorChar)))
            throw new ArgumentException("Enter only an executable name, such as FutureCad.exe, or browse to a full path.");

        var normalized = fullPath ? Path.GetFullPath(value) : value;
        var fileName = Path.GetFileName(normalized);
        if (fileName.Length <= 4 || !fileName.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ||
            fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            throw new ArgumentException("Enter a valid Windows .exe name, such as FutureCad.exe.");
        return normalized;
    }
}
