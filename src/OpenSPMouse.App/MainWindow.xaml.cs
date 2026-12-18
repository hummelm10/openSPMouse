using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using OpenSPMouse.App.Hardware;
using OpenSPMouse.App.Integrations;
using OpenSPMouse.App.Updates;
using OpenSPMouse.Core;
using OpenSPMouse.Core.Display;
using OpenSPMouse.Core.Profiles;
using TextBox = System.Windows.Controls.TextBox;
using ComboBox = System.Windows.Controls.ComboBox;
using Image = System.Windows.Controls.Image;
using Button = System.Windows.Controls.Button;
using OpenFileDialog = Microsoft.Win32.OpenFileDialog;
using WpfBrush = System.Windows.Media.Brush;
using WpfColor = System.Windows.Media.Color;

namespace OpenSPMouse.App;

public partial class MainWindow : Window
{
    private static readonly string[] CompetingProcessNames = ["3DxService", "3dxnlserver", "LCDMon"];
    private static readonly WpfBrush FusionErrorBackground = new SolidColorBrush(WpfColor.FromRgb(0xFD, 0xE8, 0xE7));
    private static readonly WpfBrush FusionErrorBorder = new SolidColorBrush(WpfColor.FromRgb(0xB4, 0x23, 0x18));
    private static readonly WpfBrush FusionErrorTitle = new SolidColorBrush(WpfColor.FromRgb(0x8E, 0x1A, 0x15));
    private static readonly WpfBrush FusionErrorText = new SolidColorBrush(WpfColor.FromRgb(0x69, 0x22, 0x1E));
    private static readonly WpfBrush FusionPendingBackground = new SolidColorBrush(WpfColor.FromRgb(0xFF, 0xF3, 0xD6));
    private static readonly WpfBrush FusionPendingBorder = new SolidColorBrush(WpfColor.FromRgb(0xD4, 0x9B, 0x35));
    private static readonly WpfBrush FusionPendingTitle = new SolidColorBrush(WpfColor.FromRgb(0x6E, 0x48, 0x00));
    private readonly ProfileStore _store = new();
    private readonly ProfileDocument _profiles;
    private readonly IntegrationManager _integrations = new();
    private readonly BrowserTabSignalMonitor _browserTabs = new();
    private readonly bool _diagnosticNoInput = Environment.GetCommandLineArgs()
        .Skip(1).Contains("--diagnostic-no-input", StringComparer.Ordinal);
    private readonly bool _diagnosticNoDisplay = Environment.GetCommandLineArgs()
        .Skip(1).Contains("--diagnostic-no-display", StringComparer.Ordinal);
    private readonly DispatcherTimer _foregroundTimer = new() { Interval = TimeSpan.FromMilliseconds(400) };
    private readonly DispatcherTimer _displayTimer = new() { Interval = TimeSpan.FromMilliseconds(180) };
    private readonly SemaphoreSlim _displayRefreshGate = new(1, 1);
    private readonly DispatcherTimer _longHoldTimer = new() { Interval = TimeSpan.FromMilliseconds(25) };
    private readonly DispatcherTimer _appletTimer = new() { Interval = TimeSpan.FromSeconds(1) };
    private readonly DispatcherTimer _pictureTransitionTimer = new()
        { Interval = TimeSpan.FromMilliseconds(120) };
    private readonly Stopwatch _buttonClock = Stopwatch.StartNew();
    private readonly Stopwatch _appletClock = Stopwatch.StartNew();
    private readonly ButtonGestureTracker _buttonGestures = new();
    private readonly LcdAppletController _applets = new();
    private readonly HttpClient _updateHttp = new();
    private readonly CancellationTokenSource _updateStop = new();
    private readonly HashSet<int> _dedicatedFunctionHolds = [];
    private readonly HashSet<int> _forwardedButtons = [];
    private readonly Dictionary<int, string> _heldModifiers = [];
    private SpacePilotProInput? _input;
    private SpacePilotProDisplay? _display;
    private System.Windows.Forms.NotifyIcon? _tray;
    private ProfileDefinition? _editingProfile;
    private ProfileDefinition _activeProfile;
    private ProfileDefinition? _lastExternalPreviewProfile;
    private string? _activeExecutable;
    private string? _activeWebOrigin;
    private string? _activeBrowserPage;
    private string _activeContext = string.Empty;
    private string _lastExternalPreviewContext = string.Empty;
    private string _editingContextId = string.Empty;
    private string _lastExternalProfile = "none";
    private string? _loadError;
    private int _editingButtonKey = 13;
    private IReadOnlyList<ActionPresetCatalog.Preset> _actionPresets = [];
    private string? _defaultShortIcon;
    private string? _defaultLongIcon;
    private string _defaultShortLabel = string.Empty;
    private string _defaultLongLabel = string.Empty;
    private ushort _lastBezelMask;
    private byte _brightness = 100;
    private byte _savedBrightness = 100;
    private bool _loadingEditor;
    private bool _automaticPreviewSelection = true;
    private bool _editorPreviewMode;
    private bool _editorPreviewPinned;
    private bool _exitRequested;
    private bool _shutdownStarted;
    private bool _shutdownFrameComplete;
    private bool _skipDisplayDispose;
    private bool _dirty;
    private ReleaseUpdate? _pendingUpdate;
    private IReadOnlyList<string> _pictureFiles = [];
    private BitmapSource? _pictureImage;
    private string? _pictureImagePath;
    private string? _pictureScanError;
    private CancellationTokenSource? _pictureScanCancel;
    private CancellationTokenSource? _pictureLoadCancel;
    private int _pictureLoadVersion;
    private TimeSpan _lastPictureAdvance;
    private int _lastShiftIndex = -1;
    private long _lastClockMinute = -1;
    private byte[]? _pictureTransitionFromFrame;
    private LcdPictureTransitionKind _pictureTransitionKind;
    private int _pictureTransitionSeed;
    private TimeSpan _pictureTransitionStarted;
    private static readonly TimeSpan PictureTransitionDuration = TimeSpan.FromMilliseconds(720);
    private int _reconnectTicks;
    private long _displayConnectionVersion;
    private long _displayRefreshVersion;

    public MainWindow()
    {
        try { _profiles = _store.Load(); }
        catch (Exception ex)
        {
            _profiles = new ProfileDocument();
            _loadError = ex.Message;
        }
        _brightness = (byte)_profiles.LcdBrightnessPercent;
        _savedBrightness = _brightness;
        _dirty = _profiles.HasUnsavedProfileMigration;
        _activeProfile = _profiles.GlobalProfile;
        InitializeComponent();
        LoadLaunchSettings();
        UpdateBrightnessLabel();
        LoadAppletSettings();
        _applets.ShowStartupChooser();
        _loadingEditor = true;
        ProfileList.ItemsSource = _profiles.Profiles;
        ButtonKeyCombo.ItemsSource = Enumerable.Range(1, 64).ToArray();
        ShortKindCombo.ItemsSource = Enum.GetValues<ButtonActionKind>();
        LongKindCombo.ItemsSource = Enum.GetValues<ButtonActionKind>();
        _loadingEditor = false;
        ProfileList.SelectedItem = _profiles.GlobalProfile;
        ButtonKeyCombo.SelectedItem = _editingButtonKey;
        _automaticPreviewSelection = false;
        _foregroundTimer.Tick += ForegroundTimer_Tick;
        _displayTimer.Tick += DisplayTimer_Tick;
        _longHoldTimer.Tick += LongHoldTimer_Tick;
        _appletTimer.Tick += AppletTimer_Tick;
        _pictureTransitionTimer.Tick += PictureTransitionTimer_Tick;
        _integrations.StatusChanged += status => Dispatcher.BeginInvoke(() =>
        {
            ShowIntegrationStatus(status);
            UpdateFusionAddInNotice();
        });
        _integrations.ActiveContextChanged += context => Dispatcher.BeginInvoke(() =>
        {
            var selectedContext = _profiles.ActiveContextFor(_activeProfile, context,
                _activeBrowserPage);
            if (!string.Equals(_activeContext, selectedContext, StringComparison.Ordinal))
            {
                ReleasePressedButtons();
                if (_activeExecutable is not null) NoteApplicationAppletActivity();
            }
            _activeContext = selectedContext;
            if (!_editorPreviewMode && _activeExecutable is not null)
                _lastExternalPreviewContext = selectedContext;
            UpdateRuntimeContextStatus();
            RequestDisplayRefresh();
        });
    }

    private async void Window_Loaded(object sender, RoutedEventArgs e)
    {
        if (_loadError is not null)
        {
            MessageStatus.Text = "Profile load failed; defaults shown. Existing file was not changed.";
            System.Windows.MessageBox.Show(this, _loadError, "Profile load failed", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
        CreateTray();
        _browserTabs.Start();
        if (StartMinimizedToTray)
        {
            if (_tray is not null) Hide();
            else
            {
                // Keep a way back into the app if Windows cannot show a tray icon.
                ShowInTaskbar = true;
                WindowState = WindowState.Normal;
                Activate();
            }
        }
        ApplyStartupRegistration();
        if (_diagnosticNoInput)
        {
            InputStatus.Text = "Paused (diagnostic)";
            InputStatus.ToolTip = "SpacePilot Raw Input is paused. Browser detection, " +
                "integration connections, and the desktop preview remain active.";
        }
        else
        {
            try
            {
                _input = new SpacePilotProInput();
                _input.MotionReceived += OnMotion;
                _input.ButtonChanged += OnButton;
                _input.ConnectionChanged += OnInputConnectionChanged;
                _input.Start();
                InputStatus.Text = _input.IsConnected ? "Connected" : "Waiting";
            }
            catch (Exception ex)
            {
                InputStatus.Text = "Unavailable";
                MessageStatus.Text = ex.Message;
            }
        }
        if (_diagnosticNoDisplay)
        {
            DisplayStatus.Text = "Paused (diagnostic)";
            DisplayStatus.ToolTip = "Physical LCD USB output and bezel input are paused. " +
                (_diagnosticNoInput ? "SpacePilot HID input is also paused. " :
                    "SpacePilot HID input remains active. ") +
                "The desktop preview remains active.";
        }
        else
        {
            _display = new SpacePilotProDisplay();
            _display.BezelMaskChanged += mask => Dispatcher.BeginInvoke(() => OnBezel(mask));
            OpenDisplay();
        }
        UpdateCompetingSoftwareWarning();
        try { await _integrations.StartAsync(); }
        catch (Exception ex) { IntegrationStatus.Text = ex.Message; }
        if (_shutdownStarted) return;
        ForegroundTimer_Tick(this, EventArgs.Empty);
        _foregroundTimer.Start();
        _appletTimer.Start();
        _ = ScanPicturesAsync();
        RequestDisplayRefresh();
        if (InstalledBuild.TryGetStableVersion(typeof(MainWindow).Assembly, out var installed))
            _ = CheckForUpdatesAfterStartupAsync(installed,
                new DispatcherSynchronizationContext(Dispatcher));
    }

    private async Task CheckForUpdatesAfterStartupAsync(SemanticVersion installed,
        SynchronizationContext uiContext)
    {
        try
        {
            // Device and integration startup should finish before optional network work.
            await Task.Delay(TimeSpan.FromSeconds(10), _updateStop.Token).ConfigureAwait(false);
            await UpdatePromptCoordinator.CheckAndPostAsync(
                new GitHubReleaseUpdateChecker(_updateHttp), installed, uiContext,
                OfferUpdate, _updateStop.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) { }
        catch (Exception) { /* Update checks must not interrupt device operation. */ }
    }

    private void OfferUpdate(ReleaseUpdate update)
    {
        if (_exitRequested) return;
        _pendingUpdate = update;
        MessageStatus.Text = $"OpenSPMouse {update.Version} is available";
        if (IsActive && IsVisible)
        {
            PromptForUpdate();
            return;
        }
        if (_tray is null) return;
        try
        {
            _tray.BalloonTipTitle = "OpenSPMouse update available";
            _tray.BalloonTipText = $"Version {update.Version} is available. Open OpenSPMouse to see the download link.";
            _tray.ShowBalloonTip(8000);
        }
        catch (Exception) { /* The in-app prompt remains available. */ }
    }

    private void PromptForUpdate()
    {
        if (_exitRequested) return;
        var update = _pendingUpdate;
        if (update is null) return;
        _pendingUpdate = null;
        var answer = System.Windows.MessageBox.Show(this,
            $"OpenSPMouse {update.Version} is available. Open its GitHub release page to download the installer?",
            "OpenSPMouse update", MessageBoxButton.YesNo, MessageBoxImage.Information);
        if (answer != MessageBoxResult.Yes) return;
        try
        {
            Process.Start(new ProcessStartInfo(update.ReleasePage.AbsoluteUri) { UseShellExecute = true });
            MessageStatus.Text = "Opened the OpenSPMouse release page";
        }
        catch (Exception ex) { MessageStatus.Text = "Could not open the release page: " + ex.Message; }
    }

    private void CreateTray()
    {
        try
        {
            var menu = new System.Windows.Forms.ContextMenuStrip();
            menu.Items.Add("Open OpenSPMouse", null, (_, _) => Dispatcher.BeginInvoke(ShowFromTray));
            menu.Items.Add("Exit", null, (_, _) => Dispatcher.BeginInvoke(() => { _exitRequested = true; Close(); }));
            var appIcon = Environment.ProcessPath is { } executable
                ? System.Drawing.Icon.ExtractAssociatedIcon(executable) : null;
            _tray = new System.Windows.Forms.NotifyIcon
            {
                Icon = appIcon ?? System.Drawing.SystemIcons.Application,
                Text = "OpenSPMouse",
                Visible = true,
                ContextMenuStrip = menu
            };
            _tray.DoubleClick += (_, _) => Dispatcher.BeginInvoke(ShowFromTray);
            _tray.BalloonTipClicked += (_, _) => Dispatcher.BeginInvoke(() =>
            {
                ShowFromTray();
                PromptForUpdate();
            });
        }
        catch (Exception ex) { MessageStatus.Text = "Tray unavailable: " + ex.Message; }
    }

    private void ShowFromTray()
    {
        ShowInTaskbar = true;
        Show();
        WindowState = WindowState.Normal;
        Activate();
    }

    private void Window_Activated(object sender, EventArgs e)
    {
        DeactivateForEditor();
        if (_pendingUpdate is not null) Dispatcher.BeginInvoke((Action)PromptForUpdate);
    }
    private void Window_Deactivated(object sender, EventArgs e) => Dispatcher.BeginInvoke((Action)UpdateForegroundProfile);

    private void DeactivateForEditor()
    {
        _onshapeResearchPipe?.Revoke();
        var wasEditorPreview = _editorPreviewMode;
        _editorPreviewMode = true;
        if (!wasEditorPreview) NoteApplicationAppletActivity();
        if (_activeExecutable is null && ActiveAppStatus.Text == "Editor")
        {
            if (!wasEditorPreview) RequestDisplayRefresh();
            return;
        }
        if (_activeExecutable is not null)
        {
            _lastExternalPreviewProfile = _activeProfile;
            _lastExternalPreviewContext = _activeContext;
        }
        ReleasePressedButtons();
        _integrations.SetActiveProcess(null);
        _activeExecutable = null;
        _activeWebOrigin = null;
        _activeBrowserPage = null;
        _activeProfile = _profiles.GlobalProfile;
        _activeContext = string.Empty;
        if (!_editorPreviewPinned) FollowLastActiveProfileForPreview();
        RuntimeContextStatus.Text = string.Empty;
        ActiveAppStatus.Text = "Editor";
        ShowIntegrationStatus(_integrations.Status);
        UpdateMitCadRuntimeNotice();
        UpdateFusionAddInNotice();
        UpdateOnshapeSetupNotice();
        RequestDisplayRefresh();
    }

    private void FollowLastActiveProfileForPreview()
    {
        var profile = _lastExternalPreviewProfile;
        if (profile is null || !_profiles.Profiles.Contains(profile)) return;
        _automaticPreviewSelection = true;
        try
        {
            _editingContextId = _lastExternalPreviewContext;
            if (!ReferenceEquals(ProfileList.SelectedItem, profile)) ProfileList.SelectedItem = profile;
            else
            {
                LoadButtonContext(profile);
                LoadButton(profile, _editingButtonKey);
            }
        }
        finally { _automaticPreviewSelection = false; }
    }

    private void PinEditorPreview()
    {
        _editorPreviewPinned = true;
        if (FollowActivePreviewCheck.IsChecked != true) return;
        _automaticPreviewSelection = true;
        try { FollowActivePreviewCheck.IsChecked = false; }
        finally { _automaticPreviewSelection = false; }
    }

    private void FollowActivePreview_Changed(object sender, RoutedEventArgs e)
    {
        if (_automaticPreviewSelection) return;
        _editorPreviewPinned = FollowActivePreviewCheck.IsChecked != true;
        if (!_editorPreviewPinned && _editorPreviewMode) FollowLastActiveProfileForPreview();
        RequestDisplayRefresh();
    }

    private async void Window_Closing(object? sender, CancelEventArgs e)
    {
        if (!_exitRequested && _tray is not null)
        {
            e.Cancel = true;
            Hide();
            return;
        }
        if (!_shutdownFrameComplete)
        {
            e.Cancel = true;
            if (_shutdownStarted) return;
            _shutdownStarted = true;
            if (_onshapeResearchPipe is not null)
                await _onshapeResearchPipe.StopAsync(TimeSpan.FromMilliseconds(200));
            _foregroundTimer.Stop();
            _displayTimer.Stop();
            _longHoldTimer.Stop();
            _appletTimer.Stop();
            _pictureTransitionTimer.Stop();
            Interlocked.Increment(ref _displayRefreshVersion);
            Interlocked.Increment(ref _displayConnectionVersion);

            try
            {
                var display = _display;
                if (display?.IsConnected == true)
                {
                    var stoppedFrame = LcdAppletRenderer.RenderStopped(_brightness);
                    var result = await LcdShutdownWriter.WriteAsync(_displayRefreshGate,
                        token => display.WriteFrameAsync(stoppedFrame.Rgb565, token),
                        TimeSpan.FromSeconds(3));
                    // A timed-out WinUSB transfer may still own its internal
                    // write lock. Process exit will close its handles without
                    // blocking the UI thread in Display.Dispose().
                    _skipDisplayDispose = result == LcdShutdownWriteResult.TimedOut;
                }
            }
            catch (Exception) { /* A disconnected LCD must not prevent app exit. */ }
            finally
            {
                _shutdownFrameComplete = true;
                // Avoid a recursive Close when there was no connected LCD to await.
                _ = Dispatcher.BeginInvoke((Action)Close);
            }
            return;
        }
        _foregroundTimer.Stop();
        _displayTimer.Stop();
        _longHoldTimer.Stop();
        _appletTimer.Stop();
        _pictureTransitionTimer.Stop();
        _pictureScanCancel?.Cancel();
        _pictureLoadCancel?.Cancel();
        _updateStop.Cancel();
        _updateHttp.Dispose();
        _updateStop.Dispose();
        Interlocked.Increment(ref _displayConnectionVersion);
        SaveCurrentEditor();
        if (_dirty) SaveProfiles();
        ReleasePressedButtons();
        _input?.Dispose();
        if (!_skipDisplayDispose) _display?.Dispose();
        _browserTabs.Dispose();
        _tray?.Dispose();
        _ = _integrations.DisposeAsync();
    }

    private void OpenDisplay()
    {
        if (_shutdownStarted || _display is null) return;
        try
        {
            bool connected = _display.TryOpen();
            DisplayStatus.Text = connected ? "Connected" : "Unavailable";
            if (connected)
            {
                _lastBezelMask = 0;
                var connection = Interlocked.Increment(ref _displayConnectionVersion);
                _ = ApplyBrightnessAsync();
                _ = RefreshAfterDisplayConnectAsync(connection);
            }
            if (!_display.IsConnected && _display.LastError is not null)
                DisplayStatus.ToolTip = _display.LastError;
        }
        catch (Exception ex)
        {
            DisplayStatus.Text = "Unavailable";
            DisplayStatus.ToolTip = ex.Message;
        }
    }

    private async Task RefreshAfterDisplayConnectAsync(long connection)
    {
        // WinUSB can accept the first full frame before the LCD has finished
        // initializing. Send one current page again after it has settled.
        await Task.Delay(TimeSpan.FromMilliseconds(900));
        if (connection == Volatile.Read(ref _displayConnectionVersion) &&
            _display?.IsConnected == true)
            RequestDisplayRefresh();
    }

    private void OnInputConnectionChanged(bool connected)
    {
        InputStatus.Text = connected ? "Connected" : "Waiting";
        if (connected) return;
        _onshapeResearchPipe?.Revoke();
        _integrations.UpdateMotion(MotionFrame.Zero);
        ReleasePressedButtons();
    }

    private void ReleasePressedButtons()
    {
        _onshapeResearchPipe?.Revoke();
        _onshapeKeyboardMotion.NextChord(MotionFrame.Zero, false, _buttonClock.Elapsed);
        _longHoldTimer.Stop();
        foreach (var key in _forwardedButtons)
            _integrations.ForwardButton(new ButtonEvent(key, false));
        _forwardedButtons.Clear();
        _dedicatedFunctionHolds.Clear();
        foreach (var modifier in _heldModifiers.Values) ShortcutSender.KeyUp(modifier);
        _heldModifiers.Clear();
        _buttonGestures.CancelAll();
    }

    private void OnMotion(MotionFrame motion)
    {
        var applied = _activeProfile.Axes.Apply(motion);
        if (IsMeaningfulAppletMotion(motion, _activeProfile.Axes.DeadZone) &&
            _applets.HandleCapMotion(_appletClock.Elapsed))
            RequestDisplayRefresh();
        UpdateOnshapeKeyboardMotion(applied, motion);
        UpdateOnshapeResearchMotion(applied);
        _integrations.UpdateMotion(applied);
    }

    private void OnButton(ButtonEvent edge)
    {
        var dedicatedHold = SpacePilotProFunctionKeyMap.TryGetPhysicalKeyForHold(edge.Key,
            out var physicalKey);
        var editingKey = dedicatedHold ? physicalKey : edge.Key;
        if (edge.Down)
        {
            if (editingKey is >= 13 and <= 17)
            {
                if (_applets.HandleNumberedKey(_appletClock.Elapsed)) RequestDisplayRefresh();
            }
            else _applets.NoteDeviceActivity(_appletClock.Elapsed);
            LastPressedText.Text = dedicatedHold
                ? $"Last pressed: {edge.Key} (function key {physicalKey - 12} held)"
                : "Last pressed: " + edge.Key;
            if (editingKey is >= 1 and <= 64) ButtonKeyCombo.SelectedItem = editingKey;
            UpdateForegroundProfile();
        }
        else
        {
            // A tap can finish between foreground polls. Recheck before its
            // release dispatch so a shortcut pressed in one app is canceled
            // if focus moved to another app or browser tab.
            UpdateForegroundProfile();
        }
        // Presses in the editor identify keys for mapping, without executing the
        // mapping against the editor or the previously focused CAD application.
        if (_editorPreviewMode || IsActive) return;
        if (DelegateButtonToNativeMitCad(_activeProfile, _activeExecutable)) return;
        if (dedicatedHold)
        {
            OnDedicatedFunctionHold(edge, physicalKey);
            return;
        }
        if (edge.Down)
        {
            var pressedBinding = _profiles.ResolveButton(_activeProfile, edge.Key, _activeContext);
            if (!_buttonGestures.PressKey(edge.Key, pressedBinding, _buttonClock.Elapsed)) return;
            if (pressedBinding is null)
            {
                _forwardedButtons.Add(edge.Key);
                _integrations.ForwardButton(edge);
                return;
            }
            if (pressedBinding.LongAction.Kind != ButtonActionKind.None) _longHoldTimer.Start();
            var value = pressedBinding.ShortAction.Value.Trim();
            if (pressedBinding.LongAction.Kind == ButtonActionKind.None &&
                pressedBinding.ShortAction.Kind == ButtonActionKind.Shortcut &&
                (value.Equals("Ctrl", StringComparison.OrdinalIgnoreCase) ||
                 value.Equals("Shift", StringComparison.OrdinalIgnoreCase) ||
                 value.Equals("Alt", StringComparison.OrdinalIgnoreCase)))
            {
                if (ShortcutSender.KeyDown(value)) _heldModifiers[edge.Key] = value;
            }
            return;
        }
        if (!_buttonGestures.TryRelease(edge.Key, _buttonClock.Elapsed, out var decision)) return;
        if (!_buttonGestures.HasPendingLong) _longHoldTimer.Stop();
        if (_forwardedButtons.Remove(edge.Key))
        {
            _integrations.ForwardButton(edge);
            MessageStatus.Text = decision.WasHeld ? $"Button {edge.Key} held" : $"Button {edge.Key} pressed";
            return;
        }
        if (_heldModifiers.Remove(edge.Key, out var heldKey))
        {
            ShortcutSender.KeyUp(heldKey);
            return;
        }
        if (decision.Binding is null) return;
        MessageStatus.Text = decision.WasHeld ? $"Button {edge.Key} held" : $"Button {edge.Key} pressed";
        if (decision.LongAlreadySent) return;
        var action = decision.RunLongOnRelease ? decision.Binding.LongAction : decision.Binding.ShortAction;
        _ = ExecuteActionAsync(action);
    }

    private void OnDedicatedFunctionHold(ButtonEvent edge, int physicalKey)
    {
        if (edge.Down)
        {
            if (!_dedicatedFunctionHolds.Add(edge.Key)) return;
            var action = SpacePilotProFunctionKeyMap.ResolveHoldAction(_profiles,
                _activeProfile, edge.Key, _activeContext);
            if (action is not null)
            {
                MessageStatus.Text = $"Button {physicalKey} held";
                _ = ExecuteActionAsync(action);
                return;
            }
            _forwardedButtons.Add(edge.Key);
            _integrations.ForwardButton(edge);
            return;
        }
        if (!_dedicatedFunctionHolds.Remove(edge.Key)) return;
        if (_forwardedButtons.Remove(edge.Key)) _integrations.ForwardButton(edge);
    }

    private void LongHoldTimer_Tick(object? sender, EventArgs e)
    {
        // A focus change can occur between foreground polls while a key is held.
        UpdateForegroundProfile();
        if (_editorPreviewMode || IsActive)
        {
            ReleasePressedButtons();
            return;
        }
        foreach (var due in _buttonGestures.Due(_buttonClock.Elapsed))
        {
            MessageStatus.Text = $"Button {due.Key} held";
            _ = ExecuteActionAsync(due.Action);
        }
        if (!_buttonGestures.HasPendingLong) _longHoldTimer.Stop();
    }

    internal static bool DelegateButtonToNativeMitCad(ProfileDefinition profile, string? executable) =>
        profile.MitCadNavigationMode == MitCadNavigationMode.NativeDevice &&
        !string.IsNullOrWhiteSpace(executable) &&
        System.IO.Path.GetFileNameWithoutExtension(executable).Contains("mitcad", StringComparison.OrdinalIgnoreCase);

    private async Task ExecuteActionAsync(ButtonAction action)
    {
        try
        {
            switch (action.Kind)
            {
                case ButtonActionKind.None: return;
                case ButtonActionKind.Shortcut:
                    MessageStatus.Text = ShortcutSender.Send(action.Value) ? "Shortcut sent" : "Invalid or blocked shortcut";
                    break;
                case ButtonActionKind.AppCommand:
                    var commandTarget = _integrations.CommandTargetName;
                    MessageStatus.Text = (await _integrations.ExecuteAppCommandAsync(action.Value)) switch
                    {
                        AppCommandOutcome.Accepted => $"{commandTarget} command started",
                        AppCommandOutcome.Sent => "Application command sent",
                        AppCommandOutcome.Failed => $"{commandTarget} command failed",
                        AppCommandOutcome.Unconfirmed => $"{commandTarget} command not confirmed",
                        _ => "Application command unavailable"
                    };
                    break;
                case ButtonActionKind.MouseLeftClick:
                case ButtonActionKind.MouseRightClick:
                case ButtonActionKind.MouseMiddleClick:
                case ButtonActionKind.WheelUp:
                case ButtonActionKind.WheelDown:
                    MessageStatus.Text = MouseSender.Send(action.Kind) ? "Mouse action sent" : "Mouse action unavailable";
                    break;
                case ButtonActionKind.ToggleTranslation:
                    _activeProfile.Axes.TranslationEnabled = !_activeProfile.Axes.TranslationEnabled;
                    break;
                case ButtonActionKind.ToggleRotation:
                    _activeProfile.Axes.RotationEnabled = !_activeProfile.Axes.RotationEnabled;
                    break;
                case ButtonActionKind.ToggleDominant:
                    _activeProfile.Axes.DominantAxisOnly = !_activeProfile.Axes.DominantAxisOnly;
                    break;
                case ButtonActionKind.OpenSettings:
                    ShowFromTray();
                    MessageStatus.Text = "Settings opened";
                    break;
                case ButtonActionKind.IncreaseSensitivity:
                    _activeProfile.Axes.ScaleSensitivity(1.1);
                    MessageStatus.Text = "Motion sensitivity increased";
                    break;
                case ButtonActionKind.DecreaseSensitivity:
                    _activeProfile.Axes.ScaleSensitivity(1.0 / 1.1);
                    MessageStatus.Text = "Motion sensitivity decreased";
                    break;
            }
            if (action.Kind is ButtonActionKind.ToggleTranslation or ButtonActionKind.ToggleRotation or ButtonActionKind.ToggleDominant
                or ButtonActionKind.IncreaseSensitivity or ButtonActionKind.DecreaseSensitivity)
            {
                _dirty = true;
                if (_editingProfile == _activeProfile) LoadAxes(_activeProfile);
                RequestDisplayRefresh();
                if (action.Kind is ButtonActionKind.ToggleTranslation or ButtonActionKind.ToggleRotation or ButtonActionKind.ToggleDominant)
                    SaveProfiles();
            }
        }
        catch (Exception ex) { MessageStatus.Text = ex.Message; }
    }

    private void ForegroundTimer_Tick(object? sender, EventArgs e)
    {
        if (++_reconnectTicks % 5 == 0 && _display is { IsConnected: false })
        {
            OpenDisplay();
            if (_display?.IsConnected == true) RequestDisplayRefresh();
        }
        if (_reconnectTicks % 12 == 0) UpdateCompetingSoftwareWarning();
        if (_reconnectTicks % 3 == 0) UpdateFusionAddInNotice();
        UpdateForegroundProfile();
        CheckOnshapeResearchOwnership();
    }

    private void UpdateForegroundProfile()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == new WindowInteropHelper(this).Handle)
        {
            DeactivateForEditor();
            return;
        }
        if (hwnd == IntPtr.Zero) return;
        GetWindowThreadProcessId(hwnd, out uint processId);
        if (processId == 0) return;
        if (processId == (uint)Environment.ProcessId)
        {
            DeactivateForEditor();
            return;
        }
        string executable;
        try
        {
            using var process = Process.GetProcessById((int)processId);
            try { executable = process.MainModule?.FileName ?? process.ProcessName + ".exe"; }
            catch { executable = process.ProcessName + ".exe"; }
        }
        catch { return; }
        var browserTarget = _browserTabs.VerifiedTarget(hwnd, executable);
        var webOrigin = browserTarget?.Origin;
        var browserPage = browserTarget?.Page;
        var targetProfile = _profiles.ForForegroundTarget(executable, webOrigin);
        if (string.Equals(executable, _activeExecutable, StringComparison.OrdinalIgnoreCase) &&
            string.Equals(webOrigin, _activeWebOrigin, StringComparison.OrdinalIgnoreCase) &&
            ReferenceEquals(targetProfile, _activeProfile))
        {
            var browserPageChanged = !string.Equals(_activeBrowserPage, browserPage,
                StringComparison.Ordinal);
            _activeBrowserPage = browserPage;
            var selectedContext = _profiles.ActiveContextFor(targetProfile,
                _integrations.ActiveContext, browserPage);
            if (!string.Equals(_activeContext, selectedContext, StringComparison.Ordinal))
            {
                ReleasePressedButtons();
                _activeContext = selectedContext;
                _lastExternalPreviewContext = selectedContext;
                UpdateRuntimeContextStatus();
                ShowIntegrationStatus(_integrations.Status);
                UpdateOnshapeSetupNotice();
                RequestDisplayRefresh();
            }
            else if (browserPageChanged)
            {
                UpdateRuntimeContextStatus();
                ShowIntegrationStatus(_integrations.Status);
                UpdateOnshapeSetupNotice();
            }
            if (_editorPreviewMode)
            {
                _editorPreviewMode = false;
                RequestDisplayRefresh();
            }
            return;
        }
        ReleasePressedButtons();
        _activeExecutable = executable;
        _activeWebOrigin = webOrigin;
        _activeBrowserPage = browserPage;
        _activeProfile = targetProfile;
        _editorPreviewMode = false;
        NoteApplicationAppletActivity();
        var fileName = System.IO.Path.GetFileName(executable);
        var targetName = webOrigin is null ? fileName
            : new Uri(webOrigin).Host + " (" + fileName + ")";
        ActiveAppStatus.Text = targetName + " → " + _activeProfile.Name;
        _lastExternalProfile = ActiveAppStatus.Text;
        LastActiveProfileText.Text = "Last active: " + _lastExternalProfile;
        _integrations.SetMitCadNavigationMode(_activeProfile.MitCadNavigationMode);
        _integrations.SetActiveProcess(fileName);
        _activeContext = _profiles.ActiveContextFor(_activeProfile,
            _integrations.ActiveContext, _activeBrowserPage);
        _lastExternalPreviewProfile = _activeProfile;
        _lastExternalPreviewContext = _activeContext;
        UpdateRuntimeContextStatus();
        ShowIntegrationStatus(_integrations.Status);
        UpdateMitCadRuntimeNotice();
        UpdateFusionAddInNotice();
        UpdateOnshapeSetupNotice();
        RequestDisplayRefresh();
    }

    private void ShowIntegrationStatus(string status) =>
        IntegrationStatus.Text = _activeProfile.WebOrigin is null
            ? status
            : string.Equals(_activeProfile.WebOrigin, OnshapeDefaults.Origin,
                StringComparison.OrdinalIgnoreCase)
                ? "Onshape · " + OnshapePageName(_activeProfile, _activeContext) +
                  (_activeBrowserPage is null ? " (manual page" : " (saved browser page") +
                  (_activeProfile.OnshapeKeyboardMotionEnabled
                      ? "; experimental keyboard cap navigation; no roll or simultaneous six-axis)"
                      : "; shortcuts only; six-axis navigation unavailable)")
                : _activeProfile.Name + " website shortcut profile";

    private void UpdateRuntimeContextStatus()
    {
        if (string.Equals(_activeProfile.WebOrigin, OnshapeDefaults.Origin,
                StringComparison.OrdinalIgnoreCase))
        {
            RuntimeContextStatus.Text = "Active: " +
                OnshapePageName(_activeProfile, _activeContext) +
                (_activeBrowserPage is null ? " (manual)" : " (saved browser page)");
            return;
        }
        var contextName = _activeProfile.Contexts.FirstOrDefault(item =>
            string.Equals(item.Id, _activeContext, StringComparison.OrdinalIgnoreCase))?.Name;
        RuntimeContextStatus.Text = string.IsNullOrEmpty(_activeContext)
            ? string.Empty
            : "Active: " + (contextName ??
                (_activeContext == "fusion.sketch" ? "Sketch" : "Design"));
    }

    private static string OnshapePageName(ProfileDefinition profile, string? contextId) =>
        profile.Contexts.FirstOrDefault(context => string.Equals(context.Id,
            contextId, StringComparison.OrdinalIgnoreCase))?.Name ?? "Part Studio";

    private void UpdateCompetingSoftwareWarning()
    {
        var running = new List<string>();
        foreach (var name in CompetingProcessNames)
        {
            Process[] matches;
            try { matches = Process.GetProcessesByName(name); }
            catch (Win32Exception) { continue; }
            try
            {
                if (matches.Length > 0) running.Add(name + ".exe");
            }
            finally
            {
                foreach (var process in matches) process.Dispose();
            }
        }
        CompetingSoftwareWarning.Visibility = running.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (running.Count > 0)
            CompetingSoftwareWarningText.Text =
                "Competing 3DxWare/LCD software is running (" + string.Join(", ", running) +
                "). Stop it in Task Manager or Windows Services before using OpenSPMouse to avoid duplicate motion and LCD conflicts. Fusion may restart it.";
    }

    private void OnBezel(ushort mask)
    {
        if (_shutdownStarted) return;
        var pressed = (ushort)(mask & ~_lastBezelMask);
        _lastBezelMask = mask;
        if (pressed != 0)
        {
            var names = new List<string>();
            foreach (var (bit, name) in new (ushort Bit, string Name)[]
            {
                (0x01, "Settings"), (0x02, "Back"), (0x04, "Menu"), (0x08, "OK"),
                (0x10, "Right"), (0x20, "Left"), (0x40, "Down"),
                (0x80, "Up"), (0x200, "Light")
            })
                if ((pressed & bit) != 0) names.Add(name);
            LastLcdKeyStatus.Text = names.Count == 0 ? $"Unknown 0x{pressed:X}" : string.Join(", ", names);
        }
        if (pressed != 0) HandleAppletBezel(pressed);
    }

    private void ProfileList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingEditor) return;
        if (_editorPreviewMode && !_automaticPreviewSelection) PinEditorPreview();
        SaveCurrentEditor();
        _editingProfile = ProfileList.SelectedItem as ProfileDefinition;
        RemoveProfileButton.IsEnabled = _editingProfile is { IsGlobal: false };
        if (_editingProfile is null) return;
        _loadingEditor = true;
        SelectedProfileName.Text = _editingProfile.Name;
        SelectedExecutable.Text = _editingProfile.IsGlobal
            ? "Default for all applications"
            : _editingProfile.WebOrigin is { } origin
                ? origin + (string.IsNullOrWhiteSpace(_editingProfile.Executable)
                    ? " (Chrome or Edge)" : " (" + _editingProfile.Executable + ")")
                : _editingProfile.Executable;
        LoadAxes(_editingProfile);
        LoadButtonContext(_editingProfile);
        LoadButton(_editingProfile, _editingButtonKey);
        LoadMitCadMode(_editingProfile);
        LoadOnshapeKeyboardMode(_editingProfile);
        _loadingEditor = false;
        UpdateFusionAddInNotice();
        UpdateOnshapeSetupNotice();
        RequestDisplayRefresh();
    }

    private void LoadAxes(ProfileDefinition profile)
    {
        _loadingEditor = true;
        DeadZoneSlider.Value = profile.Axes.DeadZone;
        DeadZoneValue.Text = profile.Axes.DeadZone.ToString("F2");
        TranslationEnabledCheck.IsChecked = profile.Axes.TranslationEnabled;
        RotationEnabledCheck.IsChecked = profile.Axes.RotationEnabled;
        DominantAxisCheck.IsChecked = profile.Axes.DominantAxisOnly;
        // The cap's Y translation controls zoom; Z controls vertical pan in all three adapters.
        AxisList.ItemsSource = new[]
        {
            new AxisRow("Pan left/right", profile.Axes.Tx),
            new AxisRow("Zoom (Y)", profile.Axes.Ty),
            new AxisRow("Pan up/down (Z)", profile.Axes.Tz),
            new AxisRow("Tilt", profile.Axes.Rx),
            new AxisRow("Roll", profile.Axes.Ry),
            new AxisRow("Spin", profile.Axes.Rz)
        };
        _loadingEditor = false;
    }

    private void LoadMitCadMode(ProfileDefinition profile)
    {
        _loadingEditor = true;
        MitCadModePanel.Visibility = ShouldShowMitCadModeEditor(profile, _profiles.Profiles)
            ? Visibility.Visible : Visibility.Collapsed;
        MitCadNativeRadio.IsChecked = profile.MitCadNavigationMode == MitCadNavigationMode.NativeDevice;
        MitCadBridgeRadio.IsChecked = profile.MitCadNavigationMode == MitCadNavigationMode.OpenSPMouseBridge;
        MitCadModeHelp.Text = profile.IsGlobal
            ? "This is MitCad's fallback while no MitCad profile exists. Native uses MitCad's own 3D mouse and button assignments; MCP Bridge uses OpenSPMouse mappings. Turn off MitCad's device input before using the bridge."
            : "This MitCad profile controls the effective navigation mode. In MCP Bridge mode, turn off MitCad's own 3D mouse input to avoid duplicate motion and buttons. In Native mode, turn it back on; MitCad's own button assignments may differ from these labels.";
        _loadingEditor = false;
    }

    internal static bool ShouldShowMitCadModeEditor(ProfileDefinition profile,
        IEnumerable<ProfileDefinition> profiles)
    {
        if (IsMitCadExecutable(profile.Executable)) return true;
        return profile.IsGlobal && !profiles.Any(candidate =>
            !candidate.IsGlobal && IsMitCadExecutable(candidate.Executable));
    }

    private static bool IsMitCadExecutable(string? executable) =>
        System.IO.Path.GetFileNameWithoutExtension(executable ?? string.Empty)
            .Contains("mitcad", StringComparison.OrdinalIgnoreCase);

    private void UpdateMitCadRuntimeNotice()
    {
        if (!IsMitCadExecutable(_activeExecutable))
        {
            MitCadRuntimeNotice.Visibility = Visibility.Collapsed;
            return;
        }
        var bridge = _activeProfile.MitCadNavigationMode == MitCadNavigationMode.OpenSPMouseBridge;
        MitCadRuntimeNoticeText.Text = bridge
            ? $"MitCad · {_activeProfile.Name} profile · MCP Bridge: turn OFF MitCad's own 3D mouse input in Preferences to prevent duplicate motion and buttons."
            : $"MitCad · {_activeProfile.Name} profile · Native: turn ON MitCad's own 3D mouse input. MitCad handles motion and buttons; OpenSPMouse mappings are inactive.";
        MitCadRuntimeNotice.Visibility = Visibility.Visible;
    }

    private void UpdateFusionAddInNotice()
    {
        var fusionProfileRelevant = IsFusionExecutable(_editingProfile?.Executable) ||
            IsFusionExecutable(_activeExecutable);
        var addInConnected = _integrations.FusionConnected;
        var inspectFiles = fusionProfileRelevant && !addInConnected;
        var presence = inspectFiles ? FusionAddInLocator.Inspect().Presence :
            FusionAddInPresence.NotFoundInDefaultLocations;
        var fusionRunning = inspectFiles && presence == FusionAddInPresence.CompleteInDefaultLocation &&
            IsFusionRunning();
        var state = FusionAddInNoticePolicy.Evaluate(fusionProfileRelevant, presence,
            fusionRunning, addInConnected);
        if (state == FusionAddInNoticeState.None)
        {
            FusionAddInNotice.Visibility = Visibility.Collapsed;
            return;
        }

        var disconnected = state == FusionAddInNoticeState.Disconnected;
        FusionAddInNotice.Background = disconnected ? FusionPendingBackground : FusionErrorBackground;
        FusionAddInNotice.BorderBrush = disconnected ? FusionPendingBorder : FusionErrorBorder;
        FusionAddInNoticeTitle.Foreground = disconnected ? FusionPendingTitle : FusionErrorTitle;
        FusionAddInNoticeText.Foreground = disconnected ? FusionPendingTitle : FusionErrorText;
        FusionAddInNoticeTitle.Text = state switch
        {
            FusionAddInNoticeState.Disconnected => "Fusion add-in not connected",
            FusionAddInNoticeState.Incomplete => "Fusion add-in installation incomplete",
            _ => "Fusion add-in missing"
        };
        FusionAddInNoticeText.Text = state switch
        {
            FusionAddInNoticeState.Disconnected =>
                "Fusion is running, but the add-in has not connected. Six-axis navigation and Fusion tool commands are unavailable. Enable OpenSPMouseFusion in Utilities → Scripts and Add-Ins.",
            FusionAddInNoticeState.Incomplete =>
                "Six-axis navigation and Fusion tool commands will not work. Reinstall the separate OpenSPMouse Fusion Add-In. This profile remains editable.",
            _ => "Six-axis navigation and Fusion tool commands will not work. Install the separate OpenSPMouse Fusion Add-In, or connect a copy loaded from a custom location. This profile remains editable."
        };
        FusionAddInNotice.Visibility = Visibility.Visible;
    }

    private static bool IsFusionRunning()
    {
        Process[] matches;
        try { matches = Process.GetProcessesByName("Fusion360"); }
        catch (Win32Exception) { return false; }
        try { return matches.Length > 0; }
        finally
        {
            foreach (var process in matches) process.Dispose();
        }
    }

    private static bool IsFusionExecutable(string? executable) =>
        System.IO.Path.GetFileNameWithoutExtension(executable ?? string.Empty)
            .Contains("fusion", StringComparison.OrdinalIgnoreCase);

    private void MitCadModeChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingEditor || _editingProfile is null) return;
        _editingProfile.MitCadNavigationMode = MitCadBridgeRadio.IsChecked == true
            ? MitCadNavigationMode.OpenSPMouseBridge : MitCadNavigationMode.NativeDevice;
        _dirty = true;
        if (_editingProfile == _activeProfile)
            _integrations.SetMitCadNavigationMode(_activeProfile.MitCadNavigationMode);
        UpdateMitCadRuntimeNotice();
        MessageStatus.Text = _editingProfile.MitCadNavigationMode == MitCadNavigationMode.NativeDevice
            ? "Native mode: turn MitCad's physical 3D mouse input back on"
            : "MitCad MCP bridge selected; disable MitCad's physical 3D mouse input";
    }

    private void AxisChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingEditor || _editingProfile is null) return;
        _editingProfile.Axes.DeadZone = DeadZoneSlider.Value;
        _editingProfile.Axes.TranslationEnabled = TranslationEnabledCheck.IsChecked == true;
        _editingProfile.Axes.RotationEnabled = RotationEnabledCheck.IsChecked == true;
        _editingProfile.Axes.DominantAxisOnly = DominantAxisCheck.IsChecked == true;
        DeadZoneValue.Text = DeadZoneSlider.Value.ToString("F2");
        _dirty = true;
        RequestDisplayRefresh();
        if (sender == TranslationEnabledCheck || sender == RotationEnabledCheck || sender == DominantAxisCheck)
            SaveProfiles();
    }

    private void ButtonKeyCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingEditor || _editingProfile is null || ButtonKeyCombo.SelectedItem is not int key) return;
        _editingButtonKey = key;
        LoadButton(_editingProfile, key);
    }

    private void LoadButtonContext(ProfileDefinition profile)
    {
        _loadingEditor = true;
        var executable = System.IO.Path.GetFileNameWithoutExtension(profile.Executable ?? string.Empty);
        var fusionProfile = executable.Contains("fusion", StringComparison.OrdinalIgnoreCase);
        var defaultName = fusionProfile ? "Design (default)" :
            executable.Contains("solidcraft", StringComparison.OrdinalIgnoreCase) ? "Model (default)" :
            executable.Contains("mitcad", StringComparison.OrdinalIgnoreCase) ? "Solid (default)" :
            string.Equals(profile.WebOrigin, OnshapeDefaults.Origin,
                StringComparison.OrdinalIgnoreCase) ? "Part Studio (default)" : "Default";
        var options = new List<ButtonContextOption> { new("", defaultName) };
        options.AddRange(profile.Contexts.Select(context => new ButtonContextOption(context.Id, context.Name)));
        if (fusionProfile && options.All(option => option.Id != "fusion.sketch"))
            options.Add(new ButtonContextOption("fusion.sketch", "Sketch"));
        ButtonContextPanel.Visibility = options.Count > 1 ? Visibility.Visible : Visibility.Collapsed;
        OnshapePageHelp.Visibility = string.Equals(profile.WebOrigin, OnshapeDefaults.Origin,
            StringComparison.OrdinalIgnoreCase) ? Visibility.Visible : Visibility.Collapsed;
        ButtonContextCombo.ItemsSource = options;
        var requestedContext = !_automaticPreviewSelection &&
            string.Equals(profile.WebOrigin, OnshapeDefaults.Origin,
                StringComparison.OrdinalIgnoreCase)
                ? profile.ManualContextId ?? string.Empty : _editingContextId;
        var choice = options.FirstOrDefault(option => option.Id == requestedContext) ?? options[0];
        ButtonContextCombo.SelectedItem = choice;
        _editingContextId = choice.Id;
        _loadingEditor = false;
    }

    private void ButtonContextCombo_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loadingEditor || _editingProfile is null || ButtonContextCombo.SelectedItem is not ButtonContextOption option)
            return;
        if (_editorPreviewMode && !_automaticPreviewSelection) PinEditorPreview();
        _editingContextId = option.Id;
        if (!_automaticPreviewSelection &&
            _profiles.SelectOnshapeContext(_editingProfile, option.Id))
        {
            _dirty = true;
            if (ReferenceEquals(_lastExternalPreviewProfile, _editingProfile))
                _lastExternalPreviewContext = option.Id;
            if (ReferenceEquals(_activeProfile, _editingProfile))
            {
                ReleasePressedButtons();
                _activeContext = option.Id;
                UpdateRuntimeContextStatus();
                ShowIntegrationStatus(_integrations.Status);
            }
        }
        LoadButton(_editingProfile, _editingButtonKey);
        RequestDisplayRefresh();
    }

    private void LoadButton(ProfileDefinition profile, int key)
    {
        _loadingEditor = true;
        var context = profile.Contexts.FirstOrDefault(item => item.Id == _editingContextId);
        var local = string.IsNullOrEmpty(_editingContextId)
            ? profile.Buttons.FirstOrDefault(item => item.Key == key)
            : context?.Buttons.FirstOrDefault(item => item.Key == key);
        var b = _profiles.ResolveButton(profile, key, _editingContextId) ?? new ButtonBinding { Key = key };
        BindingSourceText.Text = string.IsNullOrEmpty(_editingContextId)
            ? profile.IsGlobal ? "Global mapping" :
                local is null ? "Using global mapping; edit a field to override this key." : "Application override"
            : local is null ? "Using application/global mapping; edit a field for this context." :
                "Context override: " + (context?.Name ?? _editingContextId);
        ShortLabelBox.Text = b.ShortLabel;
        LongLabelBox.Text = b.LongLabel;
        ShortIconBox.Text = b.ShortIconPath ?? "";
        LongIconBox.Text = b.LongIconPath ?? "";
        ShortKindCombo.SelectedItem = b.ShortAction.Kind;
        LongKindCombo.SelectedItem = b.LongAction.Kind;
        ShortValueBox.Text = b.ShortAction.Value;
        LongValueBox.Text = b.LongAction.Value;
        _actionPresets = ActionPresetCatalog.ForProfile(profile, _editingContextId);
        ShortPresetCombo.ItemsSource = _actionPresets;
        LongPresetCombo.ItemsSource = _actionPresets;
        ShortPresetCombo.SelectedItem = ActionPresetCatalog.Match(_actionPresets, b.ShortAction.Kind, b.ShortAction.Value);
        LongPresetCombo.SelectedItem = ActionPresetCatalog.Match(_actionPresets, b.LongAction.Kind, b.LongAction.Value);
        var starter = StarterIconCatalog.BindingFor(profile, _editingContextId, key);
        _defaultShortIcon = starter?.ShortIconPath;
        _defaultLongIcon = starter?.LongIconPath;
        _defaultShortLabel = starter?.ShortLabel ?? string.Empty;
        _defaultLongLabel = starter?.LongLabel ?? string.Empty;
        UpdateIconPreviews();
        UpdateRestoreIconButtons();
        _loadingEditor = false;
    }

    private void ButtonEditor_Changed(object sender, RoutedEventArgs e)
    {
        if (ReferenceEquals(sender, ShortIconBox) || ReferenceEquals(sender, LongIconBox))
        {
            UpdateIconPreviews();
            UpdateRestoreIconButtons();
        }
        if (_loadingEditor || _editingProfile is null) return;
        if (ReferenceEquals(sender, ShortKindCombo) || ReferenceEquals(sender, ShortValueBox))
            SelectMatchingPreset(ShortPresetCombo, ShortKindCombo, ShortValueBox);
        if (ReferenceEquals(sender, LongKindCombo) || ReferenceEquals(sender, LongValueBox))
            SelectMatchingPreset(LongPresetCombo, LongKindCombo, LongValueBox);
        SaveButton(_editingProfile, _editingButtonKey);
        RequestDisplayRefresh();
    }

    private void SelectMatchingPreset(ComboBox picker, ComboBox kindBox, TextBox valueBox)
    {
        if (kindBox.SelectedItem is not ButtonActionKind kind) return;
        _loadingEditor = true;
        picker.SelectedItem = ActionPresetCatalog.Match(_actionPresets, kind, valueBox.Text);
        _loadingEditor = false;
    }

    private void ShortPreset_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        ApplyActionPreset(ShortPresetCombo, ShortKindCombo, ShortValueBox, ShortLabelBox, ShortIconBox,
            _defaultShortLabel, _defaultShortIcon);

    private void LongPreset_SelectionChanged(object sender, SelectionChangedEventArgs e) =>
        ApplyActionPreset(LongPresetCombo, LongKindCombo, LongValueBox, LongLabelBox, LongIconBox,
            _defaultLongLabel, _defaultLongIcon);

    private void ApplyActionPreset(ComboBox picker, ComboBox kindBox, TextBox valueBox,
        TextBox labelBox, TextBox iconBox, string defaultLabel, string? defaultIcon)
    {
        if (_loadingEditor || _editingProfile is null ||
            picker.SelectedItem is not ActionPresetCatalog.Preset preset || preset.IsCustom) return;

        var oldKind = kindBox.SelectedItem is ButtonActionKind kind ? kind : ButtonActionKind.None;
        var previous = ActionPresetCatalog.Match(_actionPresets, oldKind, valueBox.Text);
        var previousLabel = SuggestedLabel(previous);
        var replaceLabel = string.IsNullOrWhiteSpace(labelBox.Text) ||
            string.Equals(labelBox.Text, defaultLabel, StringComparison.Ordinal) ||
            (!previous.IsCustom && string.Equals(labelBox.Text, previousLabel, StringComparison.Ordinal));
        var replaceIcon = string.IsNullOrWhiteSpace(iconBox.Text) ||
            string.Equals(iconBox.Text, defaultIcon, StringComparison.OrdinalIgnoreCase) ||
            (!previous.IsCustom && string.Equals(iconBox.Text, previous.SuggestedIcon, StringComparison.OrdinalIgnoreCase));

        _loadingEditor = true;
        kindBox.SelectedItem = preset.Kind;
        valueBox.Text = preset.Value;
        if (replaceLabel) labelBox.Text = SuggestedLabel(preset);
        if (replaceIcon) iconBox.Text = preset.SuggestedIcon ?? string.Empty;
        _loadingEditor = false;
        UpdateIconPreviews();
        UpdateRestoreIconButtons();
        ButtonEditor_Changed(picker, new RoutedEventArgs());
    }

    private static string SuggestedLabel(ActionPresetCatalog.Preset preset) =>
        preset.SuggestedLabel ?? preset.Label[(preset.Label.LastIndexOf('·') + 1)..].Trim();

    private void SaveButton(ProfileDefinition profile, int key)
    {
        if (_loadingEditor) return;
        ButtonBinding b;
        if (string.IsNullOrEmpty(_editingContextId))
            b = profile.GetOrCreateButton(key);
        else
        {
            var context = profile.Contexts.FirstOrDefault(item => item.Id == _editingContextId);
            if (context is null)
            {
                var name = (ButtonContextCombo.SelectedItem as ButtonContextOption)?.Name ?? _editingContextId;
                context = new ProfileContextDefinition { Id = _editingContextId, Name = name };
                profile.Contexts.Add(context);
            }
            b = context.GetOrCreateButton(key);
        }
        b.ShortLabel = ShortLabelBox.Text.Trim();
        b.LongLabel = LongLabelBox.Text.Trim();
        b.ShortIconPath = EmptyToNull(ShortIconBox.Text);
        b.LongIconPath = EmptyToNull(LongIconBox.Text);
        b.ShortAction = new ButtonAction { Kind = ShortKindCombo.SelectedItem is ButtonActionKind sk ? sk : ButtonActionKind.None, Value = ShortValueBox.Text.Trim() };
        b.LongAction = new ButtonAction { Kind = LongKindCombo.SelectedItem is ButtonActionKind lk ? lk : ButtonActionKind.None, Value = LongValueBox.Text.Trim() };
        BindingSourceText.Text = string.IsNullOrEmpty(_editingContextId)
            ? profile.IsGlobal ? "Global mapping" : "Application override"
            : "Context override: " + (profile.Contexts.First(item => item.Id == _editingContextId).Name);
        _dirty = true;
    }

    private static string? EmptyToNull(string value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    private void SaveCurrentEditor()
    {
        if (_editingProfile is null || _loadingEditor) return;
        AxisChanged(this, new RoutedEventArgs());
    }

    private void ResetButton_Click(object sender, RoutedEventArgs e)
    {
        if (_editingProfile is null || _editingProfile.IsGlobal) return;
        var bindings = string.IsNullOrEmpty(_editingContextId)
            ? _editingProfile.Buttons
            : _editingProfile.Contexts.FirstOrDefault(context => context.Id == _editingContextId)?.Buttons;
        var local = bindings?.FirstOrDefault(b => b.Key == _editingButtonKey);
        if (local is null) return;
        bindings!.Remove(local);
        LoadButton(_editingProfile, _editingButtonKey);
        _dirty = true;
        RequestDisplayRefresh();
    }

    private void AddProfile_Click(object sender, RoutedEventArgs e)
    {
        var picker = new AddApplicationProfileDialog { Owner = this };
        if (picker.ShowDialog() != true) return;
        SaveCurrentEditor();
        var (profile, added) = ApplicationProfileRegistration.AddOrSelect(_profiles,
            picker.ExecutablePathOrName, picker.ProfileName);
        ProfileList.Items.Refresh();
        ProfileList.SelectedItem = profile;
        ReevaluateActiveProfile();
        if (added) _dirty = true;
        else MessageStatus.Text = $"{picker.ExecutableName} already has a profile; selected it for editing.";
    }

    private void RemoveProfile_Click(object sender, RoutedEventArgs e)
    {
        if (ProfileList.SelectedItem is not ProfileDefinition profile || profile.IsGlobal) return;
        if (System.Windows.MessageBox.Show(this, $"Remove profile '{profile.Name}'?", "Remove profile",
                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
        _profiles.Profiles.Remove(profile);
        ProfileList.Items.Refresh();
        ProfileList.SelectedItem = _profiles.GlobalProfile;
        ReevaluateActiveProfile();
        _dirty = true;
    }

    private void ImportProfile_Click(object sender, RoutedEventArgs e)
    {
        var picker = new OpenFileDialog { Filter = "3DxWare profile (*.xml)|*.xml", Title = "Import a 3DxWare profile" };
        if (picker.ShowDialog(this) != true) return;
        try
        {
            var preview = ProfileImportService.Preview(picker.FileName);
            var lines = new StringBuilder();
            lines.AppendLine($"Application: {preview.Profile.Name} ({preview.Profile.Executable})");
            lines.AppendLine($"Recognized actions: {preview.ImportedActions}");
            lines.AppendLine();
            foreach (var b in preview.Profile.Buttons)
                lines.AppendLine($"Button {b.Key}: {b.ShortLabel} [{b.ShortAction.Kind}] | hold: {b.LongLabel} [{b.LongAction.Kind}]");
            if (preview.Warnings.Count > 0)
            {
                lines.AppendLine().AppendLine("Needs review:");
                foreach (var warning in preview.Warnings) lines.AppendLine("• " + warning);
            }
            lines.AppendLine().AppendLine("Original XML and embedded vendor images will not be changed or copied.");
            if (!ShowImportPreview(lines.ToString())) return;
            SaveCurrentEditor();
            var match = _profiles.Profiles.FirstOrDefault(p => !p.IsGlobal &&
                string.Equals(p.Executable, preview.Profile.Executable, StringComparison.OrdinalIgnoreCase));
            if (match is not null) _profiles.Profiles.Remove(match);
            _profiles.Profiles.Add(preview.Profile);
            ProfileList.Items.Refresh();
            ProfileList.SelectedItem = preview.Profile;
            ReevaluateActiveProfile();
            _dirty = true;
            MessageStatus.Text = "Profile imported; review unsupported actions and save.";
        }
        catch (Exception ex) { System.Windows.MessageBox.Show(this, ex.Message, "Import failed", MessageBoxButton.OK, MessageBoxImage.Error); }
    }

    private bool ShowImportPreview(string text)
    {
        var dialog = new Window { Owner = this, Title = "Review imported mappings", Width = 700, Height = 520,
            WindowStartupLocation = WindowStartupLocation.CenterOwner };
        var root = new DockPanel { Margin = new Thickness(12) };
        var buttons = new StackPanel { Orientation = System.Windows.Controls.Orientation.Horizontal, HorizontalAlignment = System.Windows.HorizontalAlignment.Right };
        var accept = new Button { Content = "Import mappings", IsDefault = true };
        var cancel = new Button { Content = "Cancel", IsCancel = true };
        accept.Click += (_, _) => dialog.DialogResult = true;
        cancel.Click += (_, _) => dialog.DialogResult = false;
        buttons.Children.Add(cancel); buttons.Children.Add(accept);
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(new TextBox { Text = text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Margin = new Thickness(0, 0, 0, 10) });
        dialog.Content = root;
        return dialog.ShowDialog() == true;
    }

    private void Save_Click(object sender, RoutedEventArgs e) { SaveCurrentEditor(); SaveProfiles(); }

    private void ReevaluateActiveProfile()
    {
        _activeProfile = _profiles.ForExecutable(_activeExecutable);
        _integrations.SetMitCadNavigationMode(_activeProfile.MitCadNavigationMode);
        UpdateMitCadRuntimeNotice();
        UpdateFusionAddInNotice();
        RequestDisplayRefresh();
    }

    private void SaveProfiles()
    {
        if (_loadError is not null)
        {
            MessageStatus.Text = "Save blocked: repair or back up the unreadable profile file, then restart OpenSPMouse.";
            return;
        }
        try { _store.Save(_profiles); _dirty = false; MessageStatus.Text = "Profiles saved"; }
        catch (Exception ex) { MessageStatus.Text = "Save failed: " + ex.Message; }
    }

    private void ShortIcon_Click(object sender, RoutedEventArgs e) => ChooseIcon(ShortIconBox);
    private void LongIcon_Click(object sender, RoutedEventArgs e) => ChooseIcon(LongIconBox);
    private void ShortRestoreIcon_Click(object sender, RoutedEventArgs e)
    {
        if (_defaultShortIcon is not null) ShortIconBox.Text = _defaultShortIcon;
    }

    private void LongRestoreIcon_Click(object sender, RoutedEventArgs e)
    {
        if (_defaultLongIcon is not null) LongIconBox.Text = _defaultLongIcon;
    }

    private void ChooseIcon(TextBox destination)
    {
        var picker = new OpenFileDialog { Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp", Title = "Choose a button icon" };
        if (picker.ShowDialog(this) == true) destination.Text = picker.FileName;
    }

    private void UpdateIconPreviews()
    {
        if (ShortIconPreview is null || LongIconPreview is null) return;
        UpdateIconPreview(ShortIconBox, ShortIconPreview, ShortIconPreviewStatus, _defaultShortIcon);
        UpdateIconPreview(LongIconBox, LongIconPreview, LongIconPreviewStatus, _defaultLongIcon);
    }

    private static void UpdateIconPreview(TextBox source, Image image, TextBlock status, string? defaultIcon)
    {
        image.Source = null;
        var configured = source.Text.Trim();
        if (configured.Length == 0)
        {
            status.Text = "No image selected";
            return;
        }
        var resolved = LcdPreviewRenderer.ResolveIconPath(configured);
        if (resolved is null || !File.Exists(resolved))
        {
            status.Text = "Image unavailable";
            return;
        }
        try
        {
            var thumbnail = new BitmapImage();
            thumbnail.BeginInit();
            thumbnail.CacheOption = BitmapCacheOption.OnLoad;
            thumbnail.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
            thumbnail.DecodePixelWidth = 64;
            thumbnail.UriSource = new Uri(Path.GetFullPath(resolved));
            thumbnail.EndInit();
            thumbnail.Freeze();
            image.Source = thumbnail;
            status.Text = string.Equals(configured, defaultIcon, StringComparison.OrdinalIgnoreCase)
                ? "Default icon" : configured.StartsWith("builtin:", StringComparison.OrdinalIgnoreCase)
                    ? "Built-in icon" : "Custom image";
        }
        catch
        {
            status.Text = "Image unavailable";
        }
    }

    private void UpdateRestoreIconButtons()
    {
        if (ShortRestoreIconButton is null || LongRestoreIconButton is null) return;
        ShortRestoreIconButton.IsEnabled = _defaultShortIcon is not null &&
            !string.Equals(ShortIconBox.Text.Trim(), _defaultShortIcon, StringComparison.OrdinalIgnoreCase);
        LongRestoreIconButton.IsEnabled = _defaultLongIcon is not null &&
            !string.Equals(LongIconBox.Text.Trim(), _defaultLongIcon, StringComparison.OrdinalIgnoreCase);
        ShortRestoreIconButton.ToolTip = _defaultShortIcon is null
            ? "This button has no bundled short-press icon." : "Restore the bundled short-press icon.";
        LongRestoreIconButton.ToolTip = _defaultLongIcon is null
            ? "This button has no bundled hold icon." : "Restore the bundled hold icon.";
    }

    private void RequestDisplayRefresh()
    {
        if (_shutdownStarted) return;
        Interlocked.Increment(ref _displayRefreshVersion);
        _displayTimer.Stop();
        _displayTimer.Start();
    }

    private async void DisplayTimer_Tick(object? sender, EventArgs e)
    {
        _displayTimer.Stop();
        await RefreshDisplayAsync();
    }

    private async Task RefreshDisplayAsync()
    {
        if (_shutdownStarted) return;
        var generation = Interlocked.Increment(ref _displayRefreshVersion);
        try
        {
            var source = LcdDisplaySourceSelector.Select(_editorPreviewMode,
                _editingProfile, _editingContextId, _activeProfile, _activeContext);
            var mode = _applets.Mode;
            var frame = mode switch
            {
                LcdDisplayMode.Chooser => LcdAppletRenderer.RenderChooser(
                    _applets.ChooserSelection, _brightness),
                LcdDisplayMode.Settings => LcdAppletRenderer.RenderSettings(
                    _applets.SettingsSelection, _brightness),
                LcdDisplayMode.PictureViewer => LcdAppletRenderer.RenderPicture(
                    _pictureImage, _pictureImage is null
                        ? _pictureScanError ?? (_pictureFiles.Count > 0 ? "Loading picture…" : null)
                        : null,
                    _applets.PicturePaused, _profiles.LcdApplets.PictureFill,
                    AppletShiftIndex(_appletClock.Elapsed), _brightness),
                LcdDisplayMode.Clock => LcdAppletRenderer.RenderClock(DateTime.Now,
                    _applets.Use24HourClock, _applets.ClockDateVisible,
                    AppletShiftIndex(_appletClock.Elapsed), _brightness),
                _ => LcdPreviewRenderer.Render(source.Profile,
                    _profiles.GlobalProfile, _brightness, source.ContextId)
            };
            if (mode == LcdDisplayMode.PictureViewer &&
                _pictureTransitionFromFrame is { } previousFrame)
            {
                var progress = (_appletClock.Elapsed - _pictureTransitionStarted) /
                    PictureTransitionDuration;
                if (progress >= 1)
                    StopPictureTransition();
                else
                {
                    var pixels = LcdPictureTransition.Blend(previousFrame,
                        frame.Rgb565, _pictureTransitionKind, progress,
                        _pictureTransitionSeed);
                    frame = (LcdPictureTransition.CreatePreview(pixels), pixels);
                }
            }
            LcdPreviewImage.Source = frame.Preview;
            var contextName = source.Profile.Contexts.FirstOrDefault(context =>
                string.Equals(context.Id, source.ContextId, StringComparison.OrdinalIgnoreCase))?.Name;
            var pageName = source.Profile.Name + (string.IsNullOrWhiteSpace(contextName)
                ? string.Empty : " · " + contextName);
            PreviewPageStatus.Text = mode switch
            {
                LcdDisplayMode.Chooser => "LCD applet chooser",
                LcdDisplayMode.Settings => "LCD settings",
                LcdDisplayMode.PictureViewer => "LCD applet: Picture Viewer",
                LcdDisplayMode.Clock => "LCD applet: Clock",
                _ => source.IsEditorPreview
                    ? "Selected page on device: " + pageName : "Live page: " + pageName
            };
            if (_display?.IsConnected != true) return;
            await _displayRefreshGate.WaitAsync();
            try
            {
                // The USB transport serializes writes. Skip frames that became
                // obsolete while a previous transfer was finishing.
                if (generation != Volatile.Read(ref _displayRefreshVersion)) return;
                await _display.WriteFrameAsync(frame.Rgb565);
                if (generation == Volatile.Read(ref _displayRefreshVersion))
                    DisplayStatus.Text = "Connected";
            }
            finally { _displayRefreshGate.Release(); }
        }
        catch (Exception ex)
        {
            if (generation == Volatile.Read(ref _displayRefreshVersion))
            {
                DisplayStatus.Text = "Unavailable";
                DisplayStatus.ToolTip = ex.Message;
            }
        }
    }

    private async void RefreshDisplay_Click(object sender, RoutedEventArgs e) => await RefreshDisplayAsync();
    private async void BrightnessDown_Click(object sender, RoutedEventArgs e)
    {
        await SetPreferredBrightnessAsync((byte)Math.Max(0, _brightness - 10));
    }
    private async void BrightnessUp_Click(object sender, RoutedEventArgs e)
    {
        await SetPreferredBrightnessAsync((byte)Math.Min(100, _brightness + 10));
    }
    private async Task SetPreferredBrightnessAsync(byte brightness)
    {
        _brightness = brightness;
        _savedBrightness = brightness;
        if (_profiles.LcdBrightnessPercent != brightness)
        {
            _profiles.LcdBrightnessPercent = brightness;
            _dirty = true;
            SaveProfiles();
        }
        UpdateBrightnessLabel();
        await ApplyBrightnessAsync();
    }
    private void UpdateBrightnessLabel()
    {
        BrightnessStatus.Text = _brightness == 0 && _profiles.LcdBrightnessPercent > 0
            ? $"Brightness: off (saved {_profiles.LcdBrightnessPercent}%)"
            : $"Brightness: {_brightness}%";
    }
    private async Task ApplyBrightnessAsync()
    {
        RequestDisplayRefresh();
        if (_display?.IsConnected != true) return;
        try { await _display.SetBrightnessAsync(_brightness); }
        catch (Exception ex) { MessageStatus.Text = ex.Message; }
    }

    [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint processId);

    private sealed record AxisRow(string Name, AxisControl Control);
    private sealed record ButtonContextOption(string Id, string Name);
}
