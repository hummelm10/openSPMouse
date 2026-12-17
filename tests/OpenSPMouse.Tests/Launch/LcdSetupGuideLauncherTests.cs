using OpenSPMouse.App;

namespace OpenSPMouse.Tests.Launch;

public sealed class LcdSetupGuideLauncherTests
{
    [Fact]
    public void InstalledHelperOpensGuideWithoutTextEntry()
    {
        var root = Path.Combine(Path.GetTempPath(), "openspmouse-lcd-guide-" + Guid.NewGuid());
        var helperDirectory = Path.Combine(root, "lcd-setup");
        Directory.CreateDirectory(helperDirectory);
        var helper = Path.Combine(helperDirectory, "SpacePilotPro-LcdSetup.ps1");
        var powershell = Path.Combine(root, "powershell.exe");
        try
        {
            File.WriteAllText(helper, string.Empty);
            File.WriteAllText(powershell, string.Empty);

            var start = LcdSetupGuideLauncher.CreateStartInfo(root, powershell);

            Assert.NotNull(start);
            Assert.Equal(powershell, start.FileName);
            Assert.True(start.UseShellExecute);
            Assert.Equal(new[]
            {
                "-NoProfile", "-WindowStyle", "Hidden", "-ExecutionPolicy", "Bypass",
                "-File", helper, "-Action", "Guide"
            }, start.ArgumentList);
        }
        finally
        {
            File.Delete(helper);
            File.Delete(powershell);
            Directory.Delete(helperDirectory);
            Directory.Delete(root);
        }
    }

    [Fact]
    public void DevelopmentBuildWithoutHelperHasNoLaunchCommand()
    {
        Assert.Null(LcdSetupGuideLauncher.CreateStartInfo(Path.GetTempPath(),
            Path.Combine(Path.GetTempPath(), "powershell.exe")));
    }
}
