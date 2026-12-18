namespace OpenSPMouse.Core.Display;

/// <summary>The selectable pages on the SpacePilot Pro display.</summary>
public enum LcdAppletPage
{
    FunctionPage = 0,
    PictureViewer = 1,
    Clock = 2
}

/// <summary>The current display mode, including the transient chooser.</summary>
public enum LcdDisplayMode
{
    FunctionPage = 0,
    Chooser = 1,
    PictureViewer = 2,
    Clock = 3,
    Settings = 4
}

public enum LcdSettingsItem
{
    Brightness = 0,
    DesktopSettings = 1
}

public enum LcdBezelKey
{
    Menu,
    Back,
    Ok,
    Left,
    Right,
    Settings,
    Up,
    Down,
    Light
}

/// <summary>
/// A display-independent instruction for the host. Brightness and physical
/// frame writing stay in the host, so this state machine has no device access.
/// </summary>
public readonly record struct LcdAppletEffect(
    bool NeedsRefresh = false,
    bool OpenSettings = false,
    int BrightnessDelta = 0,
    bool ToggleImageBlank = false);

/// <summary>
/// Routes bezel and device activity without consulting the foreground app.
/// All times are monotonic elapsed times supplied by the host Stopwatch.
/// The host keeps normal numbered-key actions and motion routing; it calls
/// this controller first to restore the function page when needed.
/// </summary>
public sealed class LcdAppletController
{
    private TimeSpan _lastActivity;
    private TimeSpan? _idleAfter;
    private LcdAppletPage _idleApplet = LcdAppletPage.PictureViewer;
    private LcdDisplayMode _chooserReturnMode = LcdDisplayMode.FunctionPage;
    private LcdDisplayMode _settingsReturnMode = LcdDisplayMode.FunctionPage;
    private int _pictureCount;
    private bool _automaticIdleApplet;

    public static readonly TimeSpan SettingsAutoCloseAfter = TimeSpan.FromSeconds(30);

    public LcdDisplayMode Mode { get; private set; } = LcdDisplayMode.FunctionPage;
    public LcdAppletPage ChooserSelection { get; private set; } = LcdAppletPage.FunctionPage;
    public LcdSettingsItem SettingsSelection { get; private set; } = LcdSettingsItem.Brightness;
    public int PictureIndex { get; private set; }
    public int PictureCount => _pictureCount;
    public bool PicturePaused { get; private set; }
    public bool Use24HourClock { get; set; }
    public bool ClockDateVisible { get; set; } = true;

    /// <summary>Open the applet chooser for a new desktop-app session.</summary>
    public void ShowStartupChooser()
    {
        _chooserReturnMode = LcdDisplayMode.FunctionPage;
        ChooserSelection = LcdAppletPage.FunctionPage;
        _automaticIdleApplet = false;
        Mode = LcdDisplayMode.Chooser;
    }

    /// <summary>Null or zero disables automatic opening.</summary>
    public TimeSpan? IdleAfter
    {
        get => _idleAfter;
        set
        {
            if (value < TimeSpan.Zero) throw new ArgumentOutOfRangeException(nameof(value));
            _idleAfter = value;
        }
    }

    public LcdAppletPage IdleApplet
    {
        get => _idleApplet;
        set
        {
            if (!Enum.IsDefined(value)) throw new ArgumentOutOfRangeException(nameof(value));
            _idleApplet = value;
        }
    }

    /// <summary>Update the available image count after a folder scan.</summary>
    public bool SetPictureCount(int count)
    {
        if (count < 0) throw new ArgumentOutOfRangeException(nameof(count));
        if (count == _pictureCount) return false;
        _pictureCount = count;
        if (PictureIndex >= count) PictureIndex = 0;
        return Mode == LcdDisplayMode.PictureViewer;
    }

    /// <summary>Advance one slide when the viewer is open and not paused.</summary>
    public bool AdvancePicture()
    {
        if (Mode != LcdDisplayMode.PictureViewer || PicturePaused || _pictureCount < 2)
            return false;
        PictureIndex = (PictureIndex + 1) % _pictureCount;
        return true;
    }

    /// <summary>Step manually or skip an unreadable image, even while paused.</summary>
    public bool StepPicture(int direction)
    {
        if (direction is not (-1 or 1)) throw new ArgumentOutOfRangeException(nameof(direction));
        if (_pictureCount < 2) return false;
        PictureIndex = (PictureIndex + direction + _pictureCount) % _pictureCount;
        return true;
    }

    /// <summary>Open a page from the desktop UI without changing CAD mappings.</summary>
    public bool ShowApplet(LcdAppletPage page, TimeSpan now)
    {
        if (!Enum.IsDefined(page)) throw new ArgumentOutOfRangeException(nameof(page));
        NoteDeviceActivity(now);
        _automaticIdleApplet = false;
        var next = ToMode(page);
        if (Mode == next) return false;
        Mode = next;
        return true;
    }

    public LcdAppletEffect HandleBezel(LcdBezelKey key, TimeSpan now)
    {
        if (!Enum.IsDefined(key)) throw new ArgumentOutOfRangeException(nameof(key));
        NoteDeviceActivity(now);
        _automaticIdleApplet = false;
        var changed = false;
        switch (key)
        {
            case LcdBezelKey.Menu:
                if (Mode != LcdDisplayMode.Chooser)
                {
                    if (Mode != LcdDisplayMode.Settings
                        || _settingsReturnMode != LcdDisplayMode.Chooser)
                    {
                        _chooserReturnMode = Mode == LcdDisplayMode.Settings
                            ? _settingsReturnMode : Mode;
                        ChooserSelection = ToPage(_chooserReturnMode);
                    }
                    Mode = LcdDisplayMode.Chooser;
                }
                // A second Menu press is also an explicit redraw request if an
                // in-flight startup frame briefly covered the chooser on LCD.
                changed = true;
                break;
            case LcdBezelKey.Back:
                var back = Mode == LcdDisplayMode.Chooser
                    ? _chooserReturnMode
                    : Mode == LcdDisplayMode.Settings
                        ? _settingsReturnMode : LcdDisplayMode.FunctionPage;
                changed = Mode != back;
                Mode = back;
                break;
            case LcdBezelKey.Ok:
                if (Mode == LcdDisplayMode.FunctionPage)
                {
                    _chooserReturnMode = Mode;
                    ChooserSelection = LcdAppletPage.FunctionPage;
                    Mode = LcdDisplayMode.Chooser;
                    changed = true;
                }
                else if (Mode == LcdDisplayMode.Chooser)
                {
                    Mode = ToMode(ChooserSelection);
                    changed = true;
                }
                else if (Mode == LcdDisplayMode.PictureViewer)
                {
                    PicturePaused = !PicturePaused;
                    changed = true;
                }
                else if (Mode == LcdDisplayMode.Clock)
                {
                    ClockDateVisible = !ClockDateVisible;
                    changed = true;
                }
                else if (Mode == LcdDisplayMode.Settings
                    && SettingsSelection == LcdSettingsItem.DesktopSettings)
                {
                    Mode = _settingsReturnMode;
                    return new LcdAppletEffect(NeedsRefresh: true, OpenSettings: true);
                }
                break;
            case LcdBezelKey.Left:
            case LcdBezelKey.Right:
                var direction = key == LcdBezelKey.Right ? 1 : -1;
                if (Mode == LcdDisplayMode.Settings)
                {
                    return SettingsSelection == LcdSettingsItem.Brightness
                        ? new LcdAppletEffect(NeedsRefresh: true,
                            BrightnessDelta: direction * 10)
                        : default;
                }
                if (Mode == LcdDisplayMode.FunctionPage)
                {
                    Mode = ToMode(Cycle(LcdAppletPage.FunctionPage, direction));
                    changed = true;
                }
                else if (Mode == LcdDisplayMode.Chooser)
                {
                    ChooserSelection = Cycle(ChooserSelection, direction);
                    changed = true;
                }
                else if (Mode == LcdDisplayMode.PictureViewer && _pictureCount > 0)
                {
                    changed = StepPicture(direction);
                }
                else if (Mode == LcdDisplayMode.Clock)
                {
                    Use24HourClock = !Use24HourClock;
                    changed = true;
                }
                break;
            case LcdBezelKey.Settings:
                if (Mode == LcdDisplayMode.Settings)
                {
                    Mode = _settingsReturnMode;
                }
                else
                {
                    _settingsReturnMode = Mode;
                    SettingsSelection = LcdSettingsItem.Brightness;
                    Mode = LcdDisplayMode.Settings;
                }
                return new LcdAppletEffect(NeedsRefresh: true);
            case LcdBezelKey.Up:
            case LcdBezelKey.Down:
                if (Mode == LcdDisplayMode.Chooser)
                {
                    ChooserSelection = Cycle(ChooserSelection,
                        key == LcdBezelKey.Down ? 1 : -1);
                    changed = true;
                }
                else if (Mode == LcdDisplayMode.Settings)
                {
                    SettingsSelection = SettingsSelection == LcdSettingsItem.Brightness
                        ? LcdSettingsItem.DesktopSettings : LcdSettingsItem.Brightness;
                    changed = true;
                }
                break;
            case LcdBezelKey.Light:
                return new LcdAppletEffect(NeedsRefresh: true, ToggleImageBlank: true);
        }
        return new LcdAppletEffect(NeedsRefresh: changed);
    }

    /// <summary>Return from an applet before executing the key's normal mapping.</summary>
    public bool HandleNumberedKey(TimeSpan now)
    {
        NoteDeviceActivity(now);
        _automaticIdleApplet = false;
        if (Mode == LcdDisplayMode.FunctionPage) return false;
        Mode = LcdDisplayMode.FunctionPage;
        return true;
    }

    /// <summary>
    /// Meaningful cap motion restores the function page from a passive applet.
    /// Keep the chooser and settings visible until a bezel or numbered key
    /// selects or closes them; startup cap reports must not dismiss a menu.
    /// </summary>
    public bool HandleCapMotion(TimeSpan now)
    {
        NoteDeviceActivity(now);
        if (Mode is LcdDisplayMode.Chooser or LcdDisplayMode.Settings) return false;
        _automaticIdleApplet = false;
        if (Mode == LcdDisplayMode.FunctionPage) return false;
        Mode = LcdDisplayMode.FunctionPage;
        return true;
    }

    public void NoteDeviceActivity(TimeSpan now)
    {
        if (now > _lastActivity) _lastActivity = now;
    }

    /// <summary>
    /// A real application or context change postpones the idle screen. If that
    /// screen is already showing automatically, return to function keys. A page
    /// deliberately chosen through the bezel or desktop UI stays selected.
    /// </summary>
    public bool NoteApplicationActivity(TimeSpan now)
    {
        NoteDeviceActivity(now);
        if (!_automaticIdleApplet || Mode is not
            (LcdDisplayMode.PictureViewer or LcdDisplayMode.Clock)) return false;
        _automaticIdleApplet = false;
        Mode = LcdDisplayMode.FunctionPage;
        return true;
    }

    /// <summary>
    /// Open the configured idle page once after device inactivity. The startup
    /// chooser also yields to idle protection if nobody selects an applet.
    /// </summary>
    public bool Tick(TimeSpan now)
    {
        if (Mode == LcdDisplayMode.Settings)
        {
            if (now < _lastActivity || now - _lastActivity < SettingsAutoCloseAfter)
                return false;
            Mode = _settingsReturnMode == LcdDisplayMode.Chooser
                ? LcdDisplayMode.FunctionPage : _settingsReturnMode;
            return true;
        }
        if (Mode is not (LcdDisplayMode.FunctionPage or LcdDisplayMode.Chooser)
            || _idleAfter is null
            || _idleAfter <= TimeSpan.Zero || now < _lastActivity
            || now - _lastActivity < _idleAfter)
            return false;
        var target = _idleApplet == LcdAppletPage.PictureViewer && _pictureCount == 0
            ? LcdAppletPage.Clock : _idleApplet;
        if (target == LcdAppletPage.FunctionPage) return false;
        Mode = ToMode(target);
        _automaticIdleApplet = true;
        return true;
    }

    private static LcdAppletPage Cycle(LcdAppletPage page, int direction) =>
        (LcdAppletPage)(((int)page + direction + 3) % 3);

    private static LcdDisplayMode ToMode(LcdAppletPage page) => page switch
    {
        LcdAppletPage.FunctionPage => LcdDisplayMode.FunctionPage,
        LcdAppletPage.PictureViewer => LcdDisplayMode.PictureViewer,
        LcdAppletPage.Clock => LcdDisplayMode.Clock,
        _ => throw new ArgumentOutOfRangeException(nameof(page))
    };

    private static LcdAppletPage ToPage(LcdDisplayMode mode) => mode switch
    {
        LcdDisplayMode.FunctionPage => LcdAppletPage.FunctionPage,
        LcdDisplayMode.PictureViewer => LcdAppletPage.PictureViewer,
        LcdDisplayMode.Clock => LcdAppletPage.Clock,
        _ => LcdAppletPage.FunctionPage
    };
}
