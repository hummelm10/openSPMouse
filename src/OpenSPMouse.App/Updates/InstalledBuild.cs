using System.Reflection;

namespace OpenSPMouse.App.Updates;

internal static class InstalledBuild
{
    private const string ChannelKey = "OpenSPMouseUpdateChannel";

    internal static bool TryGetStableVersion(Assembly assembly, out SemanticVersion version)
    {
        var channel = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == ChannelKey)?.Value;
        var informationalVersion = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion;
        return TryGetStableVersion(channel, informationalVersion, out version);
    }

    internal static bool TryGetStableVersion(string? channel, string? informationalVersion,
        out SemanticVersion version)
    {
        version = default;
        return string.Equals(channel, "stable", StringComparison.OrdinalIgnoreCase) &&
            SemanticVersion.TryParse(informationalVersion, out version);
    }
}
