using System.Globalization;
using System.IO;
using System.Windows;
using OpenSPMouse.Core;
using OpenSPMouse.Core.Display;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.App;

public partial class MainWindow
{
    private sealed record AppletOption(LcdAppletPage Page, string Name);

    private void LoadAppletSettings()
    {
        var settings = _profiles.LcdApplets;
        PictureFolderBox.Text = settings.PictureFolder;
        PictureIntervalBox.Text = settings.PictureIntervalSeconds.ToString(CultureInfo.CurrentCulture);
        PictureShuffleCheck.IsChecked = settings.PictureShuffle;
        PictureFillCheck.IsChecked = settings.PictureFill;
        AppletIdleSecondsBox.Text = settings.IdleAfterSeconds.ToString(CultureInfo.CurrentCulture);
        AppletShiftSecondsBox.Text = settings.ShiftIntervalSeconds.ToString(CultureInfo.CurrentCulture);
        Clock24HourCheck.IsChecked = settings.Use24HourClock;
        ClockDateCheck.IsChecked = settings.ClockShowDate;
        var choices = new[]
        {
            new AppletOption(LcdAppletPage.PictureViewer, "Picture Viewer"),
            new AppletOption(LcdAppletPage.Clock, "Clock")
        };
        IdleAppletCombo.ItemsSource = choices;
        IdleAppletCombo.SelectedItem = choices.First(choice => choice.Page == settings.IdleApplet);
        ApplyAppletControllerSettings(settings);
    }

    private void ApplyAppletControllerSettings(LcdAppletPreferences settings)
    {
        _applets.IdleAfter = settings.IdleAfterSeconds == 0
            ? null : TimeSpan.FromSeconds(settings.IdleAfterSeconds);
        _applets.IdleApplet = settings.IdleApplet;
        _applets.Use24HourClock = settings.Use24HourClock;
        _applets.ClockDateVisible = settings.ClockShowDate;
    }

    private void PictureFolderBrowse_Click(object sender, RoutedEventArgs e)
    {
        using var dialog = new System.Windows.Forms.FolderBrowserDialog
        {
            Description = "Choose pictures for the SpacePilot Pro LCD",
            UseDescriptionForTitle = true,
            SelectedPath = Directory.Exists(PictureFolderBox.Text)
                ? PictureFolderBox.Text : string.Empty
        };
        if (dialog.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            PictureFolderBox.Text = dialog.SelectedPath;
    }

    private void ApplyAppletSettings_Click(object sender, RoutedEventArgs e)
    {
        if (_loadError is not null)
        {
            MessageStatus.Text = "LCD settings cannot be saved until the profile load error is repaired.";
            return;
        }
        if (!int.TryParse(PictureIntervalBox.Text, NumberStyles.Integer,
                CultureInfo.CurrentCulture, out var pictureInterval) ||
            !int.TryParse(AppletIdleSecondsBox.Text, NumberStyles.Integer,
                CultureInfo.CurrentCulture, out var idleAfter) ||
            !int.TryParse(AppletShiftSecondsBox.Text, NumberStyles.Integer,
                CultureInfo.CurrentCulture, out var shiftInterval) ||
            IdleAppletCombo.SelectedItem is not AppletOption idleChoice)
        {
            MessageStatus.Text = "Enter valid whole numbers for the LCD timing settings.";
            return;
        }
        var updated = new LcdAppletPreferences
        {
            PictureFolder = PictureFolderBox.Text.Trim(),
            PictureIntervalSeconds = pictureInterval,
            PictureShuffle = PictureShuffleCheck.IsChecked == true,
            PictureFill = PictureFillCheck.IsChecked == true,
            IdleAfterSeconds = idleAfter,
            IdleApplet = idleChoice.Page,
            Use24HourClock = Clock24HourCheck.IsChecked == true,
            ClockShowDate = ClockDateCheck.IsChecked == true,
            ShiftIntervalSeconds = shiftInterval
        };
        try { updated.Validate(); }
        catch (InvalidDataException ex)
        {
            MessageStatus.Text = ex.Message;
            return;
        }
        SaveCurrentEditor();
        _profiles.LcdApplets = updated;
        _dirty = true;
        ApplyAppletControllerSettings(updated);
        SaveProfiles();
        // Applying also refreshes newly added or removed files in the same folder.
        _ = ScanPicturesAsync();
        RequestDisplayRefresh();
    }

    private void ShowFunctionPage_Click(object sender, RoutedEventArgs e) =>
        ShowAppletFromEditor(LcdAppletPage.FunctionPage);

    private void ShowPictureViewer_Click(object sender, RoutedEventArgs e) =>
        ShowAppletFromEditor(LcdAppletPage.PictureViewer);

    private void ShowClock_Click(object sender, RoutedEventArgs e) =>
        ShowAppletFromEditor(LcdAppletPage.Clock);

    private void ShowAppletFromEditor(LcdAppletPage page)
    {
        var previousMode = _applets.Mode;
        var previousPicture = _applets.PictureIndex;
        if (_applets.ShowApplet(page, _appletClock.Elapsed))
            AppletStateChanged(previousMode, previousPicture);
    }

    private void HandleAppletBezel(ushort pressed)
    {
        var previousMode = _applets.Mode;
        var previousPicture = _applets.PictureIndex;
        var previousClockFormat = _applets.Use24HourClock;
        var previousClockDate = _applets.ClockDateVisible;
        foreach (var (bit, key) in new (ushort Bit, LcdBezelKey Key)[]
        {
            (0x01, LcdBezelKey.Settings), (0x02, LcdBezelKey.Back),
            (0x04, LcdBezelKey.Menu), (0x08, LcdBezelKey.Ok),
            (0x10, LcdBezelKey.Right), (0x20, LcdBezelKey.Left),
            (0x40, LcdBezelKey.Down), (0x80, LcdBezelKey.Up),
            (0x200, LcdBezelKey.Light)
        })
        {
            if ((pressed & bit) == 0) continue;
            var effect = _applets.HandleBezel(key, _appletClock.Elapsed);
            if (effect.OpenSettings)
            {
                ShowFromTray();
                LcdTab.IsSelected = true;
                AppletSettingsExpander.IsExpanded = true;
            }
            if (effect.BrightnessDelta != 0)
                _ = SetPreferredBrightnessAsync((byte)Math.Clamp(
                    _brightness + effect.BrightnessDelta, 10, 100));
            if (effect.ToggleImageBlank)
            {
                if (_brightness != 0) { _savedBrightness = _brightness; _brightness = 0; }
                else _brightness = _savedBrightness;
                UpdateBrightnessLabel();
                _ = ApplyBrightnessAsync();
            }
            if (effect.NeedsRefresh) RequestDisplayRefresh();
        }
        if (previousClockFormat != _applets.Use24HourClock ||
            previousClockDate != _applets.ClockDateVisible)
        {
            _profiles.LcdApplets.Use24HourClock = _applets.Use24HourClock;
            _profiles.LcdApplets.ClockShowDate = _applets.ClockDateVisible;
            Clock24HourCheck.IsChecked = _applets.Use24HourClock;
            ClockDateCheck.IsChecked = _applets.ClockDateVisible;
            _dirty = true;
            SaveProfiles();
        }
        AppletStateChanged(previousMode, previousPicture);
    }

    private void AppletStateChanged(LcdDisplayMode previousMode, int previousPicture)
    {
        if (_applets.Mode == LcdDisplayMode.PictureViewer &&
            (previousMode != LcdDisplayMode.PictureViewer ||
             previousPicture != _applets.PictureIndex))
        {
            _lastPictureAdvance = _appletClock.Elapsed;
            BeginPictureLoad();
        }
        if (previousMode == LcdDisplayMode.PictureViewer &&
            _applets.Mode != LcdDisplayMode.PictureViewer)
        {
            _pictureLoadCancel?.Cancel();
            StopPictureTransition();
        }
        if (previousMode != _applets.Mode || previousPicture != _applets.PictureIndex)
            RequestDisplayRefresh();
    }

    private void NoteApplicationAppletActivity()
    {
        var previousMode = _applets.Mode;
        var previousPicture = _applets.PictureIndex;
        if (_applets.NoteApplicationActivity(_appletClock.Elapsed))
            AppletStateChanged(previousMode, previousPicture);
    }

    private async Task ScanPicturesAsync()
    {
        _pictureScanCancel?.Cancel();
        var cancellation = new CancellationTokenSource();
        _pictureScanCancel = cancellation;
        PictureLibraryStatus.Text = "Scanning picture folder…";
        try
        {
            var folder = _profiles.LcdApplets.PictureFolder;
            var result = await PictureLibrary.ScanAsync(folder, cancellation.Token);
            if (cancellation.IsCancellationRequested ||
                !ReferenceEquals(_pictureScanCancel, cancellation)) return;
            var files = result.Files.ToArray();
            if (_profiles.LcdApplets.PictureShuffle)
                Random.Shared.Shuffle(files);
            _pictureFiles = files;
            _pictureScanError = result.Error ?? (files.Length == 0 ? "No pictures in this folder." : null);
            _applets.SetPictureCount(files.Length);
            _pictureImage = null;
            _pictureImagePath = null;
            StopPictureTransition();
            PictureLibraryStatus.Text = files.Length == 0
                ? _pictureScanError ?? "No pictures found."
                : $"{files.Length} picture{(files.Length == 1 ? "" : "s")} found" +
                  (result.Truncated ? " (5,000-file limit)" : string.Empty);
            BeginPictureLoad();
            RequestDisplayRefresh();
        }
        catch (OperationCanceledException) { }
        catch (Exception)
        {
            if (ReferenceEquals(_pictureScanCancel, cancellation))
            {
                _pictureFiles = [];
                _applets.SetPictureCount(0);
                _pictureScanError = "Picture folder could not be read.";
                PictureLibraryStatus.Text = _pictureScanError;
                RequestDisplayRefresh();
            }
        }
    }

    private void BeginPictureLoad()
    {
        _pictureLoadCancel?.Cancel();
        var version = ++_pictureLoadVersion;
        if (_pictureFiles.Count == 0)
        {
            _pictureImage = null;
            _pictureImagePath = null;
            return;
        }
        var path = _pictureFiles[_applets.PictureIndex];
        if (_pictureImagePath == path && _pictureImage is not null) return;
        var cancellation = new CancellationTokenSource();
        _pictureLoadCancel = cancellation;
        _ = LoadSelectedPictureAsync(version, cancellation.Token);
    }

    private async Task LoadSelectedPictureAsync(int version, CancellationToken token)
    {
        try
        {
            for (var attempts = 0; attempts < _pictureFiles.Count; attempts++)
            {
                var path = _pictureFiles[_applets.PictureIndex];
                var image = await PictureLibrary.LoadAsync(path, token);
                if (token.IsCancellationRequested || version != _pictureLoadVersion) return;
                if (image is not null)
                {
                    var previousImage = _pictureImage;
                    var previousPath = _pictureImagePath;
                    if (previousImage is not null &&
                        !string.Equals(previousPath, path, StringComparison.OrdinalIgnoreCase))
                        StartPictureTransition(previousImage);
                    _pictureImage = image;
                    _pictureImagePath = path;
                    _pictureScanError = null;
                    RequestDisplayRefresh();
                    return;
                }
                if (!_applets.StepPicture(1)) break;
            }
            if (token.IsCancellationRequested || version != _pictureLoadVersion) return;
            _pictureImage = null;
            _pictureImagePath = null;
            _pictureScanError = "No readable pictures in this folder.";
            PictureLibraryStatus.Text = _pictureScanError;
            RequestDisplayRefresh();
        }
        catch (OperationCanceledException) { }
        catch (Exception)
        {
            if (token.IsCancellationRequested || version != _pictureLoadVersion) return;
            _pictureImage = null;
            _pictureImagePath = null;
            _pictureScanError = "Picture could not be loaded.";
            PictureLibraryStatus.Text = _pictureScanError;
            RequestDisplayRefresh();
        }
    }

    private void AppletTimer_Tick(object? sender, EventArgs e)
    {
        var now = _appletClock.Elapsed;
        var previousMode = _applets.Mode;
        var previousPicture = _applets.PictureIndex;
        if (_applets.Tick(now)) AppletStateChanged(previousMode, previousPicture);
        if (_applets.Mode == LcdDisplayMode.PictureViewer &&
            !_applets.PicturePaused && _applets.PictureCount > 1 &&
            now - _lastPictureAdvance >=
                TimeSpan.FromSeconds(_profiles.LcdApplets.PictureIntervalSeconds))
        {
            previousPicture = _applets.PictureIndex;
            if (_applets.AdvancePicture()) AppletStateChanged(_applets.Mode, previousPicture);
        }
        var shift = AppletShiftIndex(now);
        if (shift != _lastShiftIndex)
        {
            _lastShiftIndex = shift;
            if (_applets.Mode is LcdDisplayMode.PictureViewer or LcdDisplayMode.Clock)
                RequestDisplayRefresh();
        }
        if (_applets.Mode == LcdDisplayMode.Clock)
        {
            var minute = DateTime.Now.Ticks / TimeSpan.TicksPerMinute;
            if (minute != _lastClockMinute)
            {
                _lastClockMinute = minute;
                RequestDisplayRefresh();
            }
        }
    }

    private void StartPictureTransition(System.Windows.Media.Imaging.BitmapSource previousImage)
    {
        StopPictureTransition();
        if (_applets.Mode != LcdDisplayMode.PictureViewer) return;
        _pictureTransitionFromFrame = LcdAppletRenderer.RenderPicture(
            previousImage, null, _applets.PicturePaused, _profiles.LcdApplets.PictureFill,
            AppletShiftIndex(_appletClock.Elapsed), _brightness).Rgb565;
        _pictureTransitionKind = LcdPictureTransition.PickRandom(Random.Shared);
        _pictureTransitionSeed = Random.Shared.Next();
        _pictureTransitionStarted = _appletClock.Elapsed;
        _pictureTransitionTimer.Start();
    }

    private void StopPictureTransition()
    {
        _pictureTransitionTimer.Stop();
        _pictureTransitionFromFrame = null;
    }

    private async void PictureTransitionTimer_Tick(object? sender, EventArgs e)
    {
        if (_applets.Mode != LcdDisplayMode.PictureViewer ||
            _pictureTransitionFromFrame is null)
        {
            StopPictureTransition();
            return;
        }
        await RefreshDisplayAsync();
    }

    private int AppletShiftIndex(TimeSpan now) =>
        (int)(now.TotalSeconds / _profiles.LcdApplets.ShiftIntervalSeconds);

    internal static bool IsMeaningfulAppletMotion(MotionFrame frame, double profileDeadZone)
    {
        var threshold = Math.Max(0.08, profileDeadZone);
        return Math.Abs(frame.Tx) >= threshold || Math.Abs(frame.Ty) >= threshold ||
               Math.Abs(frame.Tz) >= threshold || Math.Abs(frame.Rx) >= threshold ||
               Math.Abs(frame.Ry) >= threshold || Math.Abs(frame.Rz) >= threshold;
    }
}
