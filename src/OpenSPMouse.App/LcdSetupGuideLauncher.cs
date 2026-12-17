using System.Diagnostics;
using System.IO;

namespace OpenSPMouse.App;

public static class LcdSetupGuideLauncher
{
    public static ProcessStartInfo? CreateStartInfo(string applicationDirectory,
        string? powershellPath = null)
    {
        var helper = Path.Combine(applicationDirectory, "lcd-setup", "SpacePilotPro-LcdSetup.ps1");
        if (!File.Exists(helper)) return null;

        var powershell = powershellPath ?? Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.System),
            "WindowsPowerShell", "v1.0", "powershell.exe");
        if (!File.Exists(powershell)) return null;

        var start = new ProcessStartInfo(powershell)
        {
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = Path.GetDirectoryName(helper)!
        };
        foreach (var argument in new[]
                 { "-NoProfile", "-WindowStyle", "Hidden", "-ExecutionPolicy", "Bypass", "-File", helper, "-Action", "Guide" })
            start.ArgumentList.Add(argument);
        return start;
    }
}
