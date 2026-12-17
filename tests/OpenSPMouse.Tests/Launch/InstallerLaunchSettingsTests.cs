using OpenSPMouse.App;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Launch;

public sealed class InstallerLaunchSettingsTests
{
    [Theory]
    [InlineData("00", false, false)]
    [InlineData("01", false, true)]
    [InlineData("10", true, false)]
    [InlineData("11", true, true)]
    public void ParsesEveryWizardChoice(string bits, bool startWithWindows, bool startInTray)
    {
        var settings = InstallerLaunchSettings.Parse(["--install-launch-settings=" + bits]);

        Assert.Equal(startWithWindows, settings.StartWithWindows);
        Assert.Equal(startInTray, settings.StartMinimizedToTray);
    }

    [Theory]
    [InlineData("--install-launch-settings=1")]
    [InlineData("--install-launch-settings=12")]
    [InlineData("--install-launch-settings=111")]
    [InlineData("--install-launch-settings=00 --other")]
    public void RejectsInvalidWizardArguments(string argument)
    {
        Assert.True(InstallerLaunchSettings.IsRequest([argument]));
        Assert.Throws<ArgumentException>(() => InstallerLaunchSettings.Parse([argument]));
    }

    [Fact]
    public void SavesWizardChoicesWithoutReplacingExistingProfileAndUpdatesStartup()
    {
        var directory = Path.Combine(Path.GetTempPath(), "openspmouse-installer-" + Guid.NewGuid());
        Directory.CreateDirectory(directory);
        var store = new ProfileStore(Path.Combine(directory, "profiles.json"));
        var runStore = new FakeRunStore();
        var startup = new WindowsStartupRegistration(runStore);
        const string executable = @"C:\Program Files\OpenSPMouse\OpenSPMouse.App.exe";
        try
        {
            var original = new ProfileDocument { LcdBrightnessPercent = 73 };
            store.Save(original);

            new InstallerLaunchSettings(true, true).Apply(store, startup, executable);
            var loaded = store.Load();
            Assert.True(loaded.StartWithWindows);
            Assert.True(loaded.StartMinimizedToTray);
            Assert.Equal(73, loaded.LcdBrightnessPercent);
            Assert.Equal(original.Profiles.Count, loaded.Profiles.Count);
            Assert.Equal('"' + executable + '"', runStore.Value);

            new InstallerLaunchSettings(false, false).Apply(store, startup, executable);
            loaded = store.Load();
            Assert.False(loaded.StartWithWindows);
            Assert.False(loaded.StartMinimizedToTray);
            Assert.Equal(73, loaded.LcdBrightnessPercent);
            Assert.Null(runStore.Value);
        }
        finally
        {
            File.Delete(store.FilePath);
            Directory.Delete(directory);
        }
    }

    private sealed class FakeRunStore : IStartupRunValueStore
    {
        public string? Value { get; private set; }
        public string? Read() => Value;
        public void Write(string command) => Value = command;
        public void Delete() => Value = null;
    }
}
