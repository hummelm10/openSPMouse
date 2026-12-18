using OpenSPMouse.Core.Display;

namespace OpenSPMouse.Tests.Display;

public sealed class LcdAppletControllerTests
{
    private static readonly TimeSpan Zero = TimeSpan.Zero;

    [Fact]
    public void StartupChooserSupportsSelectionBackAndIdleProtection()
    {
        var lcd = new LcdAppletController
        {
            IdleAfter = TimeSpan.FromSeconds(5),
            IdleApplet = LcdAppletPage.Clock
        };
        lcd.ShowStartupChooser();
        Assert.Equal(LcdDisplayMode.Chooser, lcd.Mode);
        Assert.Equal(LcdAppletPage.FunctionPage, lcd.ChooserSelection);

        lcd.HandleBezel(LcdBezelKey.Down, TimeSpan.FromSeconds(1));
        Assert.Equal(LcdAppletPage.PictureViewer, lcd.ChooserSelection);
        lcd.HandleBezel(LcdBezelKey.Back, TimeSpan.FromSeconds(2));
        Assert.Equal(LcdDisplayMode.FunctionPage, lcd.Mode);

        lcd.ShowStartupChooser();
        Assert.False(lcd.Tick(TimeSpan.FromSeconds(6)));
        Assert.True(lcd.Tick(TimeSpan.FromSeconds(7)));
        Assert.Equal(LcdDisplayMode.Clock, lcd.Mode);
        lcd.HandleBezel(LcdBezelKey.Back, TimeSpan.FromSeconds(8));
        Assert.Equal(LcdDisplayMode.FunctionPage, lcd.Mode);
    }

    [Fact]
    public void CapMotionDoesNotDismissInteractiveLcdMenus()
    {
        var lcd = new LcdAppletController();
        lcd.ShowStartupChooser();
        Assert.False(lcd.HandleCapMotion(TimeSpan.FromSeconds(1)));
        Assert.Equal(LcdDisplayMode.Chooser, lcd.Mode);
        Assert.True(lcd.HandleBezel(LcdBezelKey.Menu, TimeSpan.FromSeconds(1.5)).NeedsRefresh);
        Assert.Equal(LcdAppletPage.FunctionPage, lcd.ChooserSelection);

        lcd.HandleBezel(LcdBezelKey.Settings, TimeSpan.FromSeconds(2));
        Assert.False(lcd.HandleCapMotion(TimeSpan.FromSeconds(3)));
        Assert.Equal(LcdDisplayMode.Settings, lcd.Mode);

        lcd.HandleBezel(LcdBezelKey.Back, TimeSpan.FromSeconds(4));
        Assert.Equal(LcdDisplayMode.Chooser, lcd.Mode);
        lcd.HandleBezel(LcdBezelKey.Down, TimeSpan.FromSeconds(5));
        lcd.HandleBezel(LcdBezelKey.Ok, TimeSpan.FromSeconds(6));
        Assert.Equal(LcdDisplayMode.PictureViewer, lcd.Mode);
        Assert.True(lcd.HandleCapMotion(TimeSpan.FromSeconds(7)));
        Assert.Equal(LcdDisplayMode.FunctionPage, lcd.Mode);
    }

    [Fact]
    public void ChooserCyclesAndBackReturnsToItsPreviousPage()
    {
        var lcd = new LcdAppletController();
        Assert.Equal(LcdDisplayMode.FunctionPage, lcd.Mode);
        Assert.True(lcd.HandleBezel(LcdBezelKey.Menu, Zero).NeedsRefresh);
        Assert.Equal(LcdDisplayMode.Chooser, lcd.Mode);
        Assert.Equal(LcdAppletPage.FunctionPage, lcd.ChooserSelection);
        lcd.HandleBezel(LcdBezelKey.Right, TimeSpan.FromSeconds(1));
        Assert.Equal(LcdAppletPage.PictureViewer, lcd.ChooserSelection);
        lcd.HandleBezel(LcdBezelKey.Ok, TimeSpan.FromSeconds(2));
        Assert.Equal(LcdDisplayMode.PictureViewer, lcd.Mode);

        lcd.HandleBezel(LcdBezelKey.Menu, TimeSpan.FromSeconds(3));
        lcd.HandleBezel(LcdBezelKey.Right, TimeSpan.FromSeconds(4));
        Assert.Equal(LcdAppletPage.Clock, lcd.ChooserSelection);
        lcd.HandleBezel(LcdBezelKey.Back, TimeSpan.FromSeconds(5));
        Assert.Equal(LcdDisplayMode.PictureViewer, lcd.Mode);
        lcd.HandleBezel(LcdBezelKey.Back, TimeSpan.FromSeconds(6));
        Assert.Equal(LcdDisplayMode.FunctionPage, lcd.Mode);
    }

    [Fact]
    public void DirectCycleAndClockControlsLeaveCadStateOutOfDisplayState()
    {
        var lcd = new LcdAppletController();
        lcd.HandleBezel(LcdBezelKey.Left, Zero);
        Assert.Equal(LcdDisplayMode.Clock, lcd.Mode);
        Assert.True(lcd.ClockDateVisible);
        lcd.HandleBezel(LcdBezelKey.Ok, TimeSpan.FromSeconds(1));
        Assert.False(lcd.ClockDateVisible);
        lcd.HandleBezel(LcdBezelKey.Right, TimeSpan.FromSeconds(2));
        Assert.True(lcd.Use24HourClock);
        lcd.HandleBezel(LcdBezelKey.Back, TimeSpan.FromSeconds(3));
        Assert.Equal(LcdDisplayMode.FunctionPage, lcd.Mode);
        lcd.HandleBezel(LcdBezelKey.Right, TimeSpan.FromSeconds(4));
        Assert.Equal(LcdDisplayMode.PictureViewer, lcd.Mode);
    }

    [Fact]
    public void PictureControlsWrapAndRespectPause()
    {
        var lcd = new LcdAppletController();
        lcd.SetPictureCount(3);
        lcd.ShowApplet(LcdAppletPage.PictureViewer, Zero);
        Assert.Equal(0, lcd.PictureIndex);
        lcd.HandleBezel(LcdBezelKey.Left, TimeSpan.FromSeconds(1));
        Assert.Equal(2, lcd.PictureIndex);
        Assert.True(lcd.AdvancePicture());
        Assert.Equal(0, lcd.PictureIndex);
        lcd.HandleBezel(LcdBezelKey.Ok, TimeSpan.FromSeconds(2));
        Assert.True(lcd.PicturePaused);
        Assert.False(lcd.AdvancePicture());
        lcd.HandleBezel(LcdBezelKey.Right, TimeSpan.FromSeconds(3));
        Assert.Equal(1, lcd.PictureIndex);
        Assert.True(lcd.StepPicture(1));
        Assert.Equal(2, lcd.PictureIndex);
        Assert.True(lcd.SetPictureCount(1));
        Assert.Equal(0, lcd.PictureIndex);
        Assert.False(lcd.StepPicture(1));
    }

    [Fact]
    public void NumberedKeyAndCapMotionRestoreFunctionWithoutConsumingMappings()
    {
        var lcd = new LcdAppletController();
        lcd.ShowApplet(LcdAppletPage.Clock, Zero);
        Assert.True(lcd.HandleNumberedKey(TimeSpan.FromSeconds(1)));
        Assert.Equal(LcdDisplayMode.FunctionPage, lcd.Mode);
        Assert.False(lcd.HandleNumberedKey(TimeSpan.FromSeconds(2)));
        lcd.ShowApplet(LcdAppletPage.PictureViewer, TimeSpan.FromSeconds(3));
        Assert.True(lcd.HandleCapMotion(TimeSpan.FromSeconds(4)));
        Assert.Equal(LcdDisplayMode.FunctionPage, lcd.Mode);
    }

    [Fact]
    public void IdleUsesClockWhenPicturesAreUnavailableAndResetsOnActivity()
    {
        var lcd = new LcdAppletController
        {
            IdleAfter = TimeSpan.FromSeconds(10),
            IdleApplet = LcdAppletPage.PictureViewer
        };
        Assert.False(lcd.Tick(TimeSpan.FromSeconds(9)));
        Assert.True(lcd.Tick(TimeSpan.FromSeconds(10)));
        Assert.Equal(LcdDisplayMode.Clock, lcd.Mode);
        Assert.False(lcd.Tick(TimeSpan.FromSeconds(20)));
        Assert.True(lcd.HandleCapMotion(TimeSpan.FromSeconds(20)));
        Assert.False(lcd.Tick(TimeSpan.FromSeconds(29)));
        lcd.SetPictureCount(2);
        Assert.True(lcd.Tick(TimeSpan.FromSeconds(30)));
        Assert.Equal(LcdDisplayMode.PictureViewer, lcd.Mode);
    }

    [Fact]
    public void IdleIsIndependentOfForegroundAndReconnection()
    {
        var lcd = new LcdAppletController
        {
            IdleAfter = TimeSpan.FromSeconds(5),
            IdleApplet = LcdAppletPage.Clock
        };
        Assert.True(lcd.Tick(TimeSpan.FromSeconds(5)));
        Assert.Equal(LcdDisplayMode.Clock, lcd.Mode);
        // The display owner can resend the current frame after reconnect.
        // Re-reading the mode never changes the selected applet.
        Assert.Equal(LcdDisplayMode.Clock, lcd.Mode);
        lcd.HandleBezel(LcdBezelKey.Back, TimeSpan.FromSeconds(6));
        Assert.False(lcd.Tick(TimeSpan.FromSeconds(10)));
        Assert.True(lcd.Tick(TimeSpan.FromSeconds(11)));
        Assert.Equal(LcdDisplayMode.Clock, lcd.Mode);
    }

    [Fact]
    public void TabChangePostponesIdleAndRestoresOnlyAutomaticallyOpenedViewer()
    {
        var lcd = new LcdAppletController
        {
            IdleAfter = TimeSpan.FromSeconds(5),
            IdleApplet = LcdAppletPage.PictureViewer
        };
        lcd.SetPictureCount(2);

        Assert.False(lcd.Tick(TimeSpan.FromSeconds(4)));
        Assert.False(lcd.NoteApplicationActivity(TimeSpan.FromSeconds(4)));
        Assert.False(lcd.Tick(TimeSpan.FromSeconds(5)));
        Assert.True(lcd.Tick(TimeSpan.FromSeconds(9)));
        Assert.Equal(LcdDisplayMode.PictureViewer, lcd.Mode);

        Assert.True(lcd.NoteApplicationActivity(TimeSpan.FromSeconds(10)));
        Assert.Equal(LcdDisplayMode.FunctionPage, lcd.Mode);
        Assert.False(lcd.Tick(TimeSpan.FromSeconds(14)));

        // An explicit Picture Viewer choice remains open through app/tab changes.
        Assert.True(lcd.ShowApplet(LcdAppletPage.PictureViewer, TimeSpan.FromSeconds(15)));
        Assert.False(lcd.NoteApplicationActivity(TimeSpan.FromSeconds(16)));
        Assert.Equal(LcdDisplayMode.PictureViewer, lcd.Mode);
        Assert.True(lcd.AdvancePicture());

        lcd.HandleBezel(LcdBezelKey.Back, TimeSpan.FromSeconds(17));
        lcd.HandleBezel(LcdBezelKey.Menu, TimeSpan.FromSeconds(18));
        lcd.HandleBezel(LcdBezelKey.Down, TimeSpan.FromSeconds(19));
        lcd.HandleBezel(LcdBezelKey.Ok, TimeSpan.FromSeconds(20));
        Assert.Equal(LcdDisplayMode.PictureViewer, lcd.Mode);
        Assert.False(lcd.NoteApplicationActivity(TimeSpan.FromSeconds(21)));
        Assert.Equal(LcdDisplayMode.PictureViewer, lcd.Mode);
    }

    [Fact]
    public void SettingsScreenOwnsBrightnessAndDesktopSettingsActions()
    {
        var lcd = new LcdAppletController();
        var up = lcd.HandleBezel(LcdBezelKey.Up, Zero);
        Assert.Equal(0, up.BrightnessDelta);
        Assert.False(up.NeedsRefresh);
        Assert.True(lcd.HandleBezel(LcdBezelKey.Settings, TimeSpan.FromSeconds(1)).NeedsRefresh);
        Assert.Equal(LcdDisplayMode.Settings, lcd.Mode);
        Assert.Equal(LcdSettingsItem.Brightness, lcd.SettingsSelection);
        var right = lcd.HandleBezel(LcdBezelKey.Right, TimeSpan.FromSeconds(2));
        Assert.Equal(10, right.BrightnessDelta);
        var left = lcd.HandleBezel(LcdBezelKey.Left, TimeSpan.FromSeconds(3));
        Assert.Equal(-10, left.BrightnessDelta);
        lcd.HandleBezel(LcdBezelKey.Down, TimeSpan.FromSeconds(4));
        Assert.Equal(LcdSettingsItem.DesktopSettings, lcd.SettingsSelection);
        Assert.Equal(0, lcd.HandleBezel(LcdBezelKey.Right, TimeSpan.FromSeconds(5)).BrightnessDelta);
        var open = lcd.HandleBezel(LcdBezelKey.Ok, TimeSpan.FromSeconds(6));
        Assert.True(open.OpenSettings);
        Assert.Equal(LcdDisplayMode.FunctionPage, lcd.Mode);
        Assert.True(lcd.HandleBezel(LcdBezelKey.Light, Zero).ToggleImageBlank);
    }

    [Fact]
    public void VerticalDpadSelectsChooserEntriesAndSettingsKeyTogglesBack()
    {
        var lcd = new LcdAppletController();
        lcd.HandleBezel(LcdBezelKey.Menu, Zero);
        Assert.Equal(LcdAppletPage.FunctionPage, lcd.ChooserSelection);
        lcd.HandleBezel(LcdBezelKey.Down, TimeSpan.FromSeconds(1));
        Assert.Equal(LcdAppletPage.PictureViewer, lcd.ChooserSelection);
        lcd.HandleBezel(LcdBezelKey.Up, TimeSpan.FromSeconds(2));
        Assert.Equal(LcdAppletPage.FunctionPage, lcd.ChooserSelection);
        lcd.HandleBezel(LcdBezelKey.Up, TimeSpan.FromSeconds(3));
        Assert.Equal(LcdAppletPage.Clock, lcd.ChooserSelection);
        lcd.HandleBezel(LcdBezelKey.Settings, TimeSpan.FromSeconds(4));
        Assert.Equal(LcdDisplayMode.Settings, lcd.Mode);
        lcd.HandleBezel(LcdBezelKey.Settings, TimeSpan.FromSeconds(5));
        Assert.Equal(LcdDisplayMode.Chooser, lcd.Mode);
        Assert.Equal(LcdAppletPage.Clock, lcd.ChooserSelection);
        lcd.HandleBezel(LcdBezelKey.Back, TimeSpan.FromSeconds(6));
        Assert.Equal(LcdDisplayMode.FunctionPage, lcd.Mode);
    }

    [Fact]
    public void IdleSettingsScreenClosesAfterThirtySecondsWithoutChangingItsPage()
    {
        var lcd = new LcdAppletController();
        lcd.ShowApplet(LcdAppletPage.Clock, Zero);
        lcd.HandleBezel(LcdBezelKey.Settings, TimeSpan.FromSeconds(2));
        Assert.Equal(LcdDisplayMode.Settings, lcd.Mode);
        Assert.False(lcd.Tick(TimeSpan.FromSeconds(31)));
        Assert.True(lcd.Tick(TimeSpan.FromSeconds(32)));
        Assert.Equal(LcdDisplayMode.Clock, lcd.Mode);
        lcd.HandleBezel(LcdBezelKey.Settings, TimeSpan.FromSeconds(33));
        lcd.HandleBezel(LcdBezelKey.Up, TimeSpan.FromSeconds(55));
        Assert.False(lcd.Tick(TimeSpan.FromSeconds(84)));
        Assert.True(lcd.Tick(TimeSpan.FromSeconds(85)));
        Assert.Equal(LcdDisplayMode.Clock, lcd.Mode);
    }

    [Fact]
    public void BackReturnsFromSettingsAndNumberedKeysRestoreFunctionPage()
    {
        var lcd = new LcdAppletController();
        lcd.ShowApplet(LcdAppletPage.PictureViewer, Zero);
        lcd.HandleBezel(LcdBezelKey.Settings, TimeSpan.FromSeconds(1));
        lcd.HandleBezel(LcdBezelKey.Back, TimeSpan.FromSeconds(2));
        Assert.Equal(LcdDisplayMode.PictureViewer, lcd.Mode);
        lcd.HandleBezel(LcdBezelKey.Settings, TimeSpan.FromSeconds(3));
        Assert.True(lcd.HandleNumberedKey(TimeSpan.FromSeconds(4)));
        Assert.Equal(LcdDisplayMode.FunctionPage, lcd.Mode);
        lcd.HandleBezel(LcdBezelKey.Settings, TimeSpan.FromSeconds(5));
        Assert.False(lcd.HandleCapMotion(TimeSpan.FromSeconds(6)));
        Assert.Equal(LcdDisplayMode.Settings, lcd.Mode);
        Assert.True(lcd.HandleNumberedKey(TimeSpan.FromSeconds(7)));
        Assert.Equal(LcdDisplayMode.FunctionPage, lcd.Mode);
    }

    [Fact]
    public void InvalidSettingsAreRejected()
    {
        var lcd = new LcdAppletController();
        Assert.Throws<ArgumentOutOfRangeException>(() => lcd.IdleAfter = TimeSpan.FromSeconds(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => lcd.IdleApplet = (LcdAppletPage)42);
        Assert.Throws<ArgumentOutOfRangeException>(() => lcd.SetPictureCount(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => lcd.ShowApplet((LcdAppletPage)42, Zero));
    }
}
