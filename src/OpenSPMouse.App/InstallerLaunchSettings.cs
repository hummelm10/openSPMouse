using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.App;

/// <summary>Applies the two first-install wizard choices without opening the desktop app.</summary>
public readonly record struct InstallerLaunchSettings(bool StartWithWindows, bool StartMinimizedToTray)
{
    private const string ArgumentPrefix = "--install-launch-settings=";

    public static bool IsRequest(IReadOnlyList<string> args) =>
        args.Count > 0 && args[0].StartsWith("--install-launch-settings", StringComparison.Ordinal);

    public static InstallerLaunchSettings Parse(IReadOnlyList<string> args)
    {
        if (args.Count != 1 || !args[0].StartsWith(ArgumentPrefix, StringComparison.Ordinal))
            throw new ArgumentException("The installer launch-settings argument is invalid.", nameof(args));

        var bits = args[0].AsSpan(ArgumentPrefix.Length);
        if (bits.Length != 2 || (bits[0] is not ('0' or '1')) ||
            (bits[1] is not ('0' or '1')))
            throw new ArgumentException("The installer launch-settings argument must contain two 0/1 values.",
                nameof(args));

        return new InstallerLaunchSettings(bits[0] == '1', bits[1] == '1');
    }

    public void Apply(ProfileStore store, WindowsStartupRegistration startup,
        string executablePath)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentNullException.ThrowIfNull(startup);
        // Validate the destination before writing the profile file.
        _ = WindowsStartupRegistration.CommandFor(executablePath);

        var document = store.Load();
        document.StartWithWindows = StartWithWindows;
        document.StartMinimizedToTray = StartMinimizedToTray;
        store.Save(document);
        startup.SetEnabled(StartWithWindows, executablePath);
    }
}
