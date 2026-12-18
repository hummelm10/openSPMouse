using System.Reflection;

namespace OpenSPMouse.App;

public static class AppBuildInfo
{
    public static string DisplayVersion { get; } = Describe(typeof(AppBuildInfo).Assembly);

    internal static string Describe(Assembly assembly)
    {
        var version = assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()
            ?.InformationalVersion?.Split('+', 2)[0];
        if (string.IsNullOrWhiteSpace(version))
            version = assembly.GetName().Version?.ToString() ?? "unknown";

        var channel = assembly.GetCustomAttributes<AssemblyMetadataAttribute>()
            .FirstOrDefault(attribute => attribute.Key == "OpenSPMouseUpdateChannel")?.Value;
        return "Version " + version +
            (string.Equals(channel, "stable", StringComparison.OrdinalIgnoreCase)
                ? string.Empty : " · development build");
    }
}
