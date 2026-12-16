using OpenSPMouse.Core.Display;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.Tests.Profiles;

public sealed class LcdAppletPreferencesTests
{
    [Fact]
    public void PreferencesRoundTripWithoutChangingApplicationProfiles()
    {
        var directory = Path.Combine(Path.GetTempPath(), "OpenSPMouse-tests", Guid.NewGuid().ToString("N"));
        try
        {
            var store = new ProfileStore(Path.Combine(directory, "profiles.json"));
            var document = new ProfileDocument();
            var count = document.Profiles.Count;
            document.LcdApplets.PictureFolder = @"C:\Pictures\SpacePilot";
            document.LcdApplets.PictureIntervalSeconds = 23;
            document.LcdApplets.PictureShuffle = true;
            document.LcdApplets.PictureFill = true;
            document.LcdApplets.IdleAfterSeconds = 90;
            document.LcdApplets.IdleApplet = LcdAppletPage.Clock;
            document.LcdApplets.Use24HourClock = false;
            document.LcdApplets.ClockShowDate = false;
            document.LcdApplets.ShiftIntervalSeconds = 45;
            store.Save(document);

            var loaded = store.Load();
            Assert.Equal(count, loaded.Profiles.Count);
            Assert.Equal(@"C:\Pictures\SpacePilot", loaded.LcdApplets.PictureFolder);
            Assert.Equal(23, loaded.LcdApplets.PictureIntervalSeconds);
            Assert.True(loaded.LcdApplets.PictureShuffle);
            Assert.True(loaded.LcdApplets.PictureFill);
            Assert.Equal(90, loaded.LcdApplets.IdleAfterSeconds);
            Assert.Equal(LcdAppletPage.Clock, loaded.LcdApplets.IdleApplet);
            Assert.False(loaded.LcdApplets.Use24HourClock);
            Assert.False(loaded.LcdApplets.ClockShowDate);
            Assert.Equal(45, loaded.LcdApplets.ShiftIntervalSeconds);
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public void SchemaNineGetsDefaultAppletsWithoutChangingSavedFileUntilSave()
    {
        var directory = Path.Combine(Path.GetTempPath(), "OpenSPMouse-tests", Guid.NewGuid().ToString("N"));
        try
        {
            Directory.CreateDirectory(directory);
            var file = Path.Combine(directory, "profiles.json");
            const string original = """{"SchemaVersion":9,"LcdBrightnessPercent":87,"Profiles":[{"Name":"Global","IsGlobal":true}]}""";
            File.WriteAllText(file, original);
            var loaded = new ProfileStore(file).Load();
            Assert.Equal(ProfileDocument.CurrentSchemaVersion, loaded.SchemaVersion);
            Assert.True(loaded.HasUnsavedProfileMigration);
            Assert.Equal(87, loaded.LcdBrightnessPercent);
            Assert.Equal(LcdAppletPage.PictureViewer, loaded.LcdApplets.IdleApplet);
            Assert.Equal(300, loaded.LcdApplets.IdleAfterSeconds);
            Assert.Equal(original, File.ReadAllText(file));
        }
        finally
        {
            if (Directory.Exists(directory)) Directory.Delete(directory, recursive: true);
        }
    }

    [Theory]
    [InlineData(1, 300)]
    [InlineData(15, -1)]
    [InlineData(15, 86401)]
    public void InvalidTimingIsRejected(int pictureSeconds, int idleSeconds)
    {
        var document = new ProfileDocument();
        document.LcdApplets.PictureIntervalSeconds = pictureSeconds;
        document.LcdApplets.IdleAfterSeconds = idleSeconds;
        Assert.Throws<InvalidDataException>(document.Validate);
    }
}
