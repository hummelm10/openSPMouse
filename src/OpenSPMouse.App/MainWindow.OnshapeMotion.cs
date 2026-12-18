using System.IO;
using System.Windows;
using OpenSPMouse.App.Integrations;
using OpenSPMouse.Core;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.App;

public partial class MainWindow
{
    private static readonly TimeSpan OnshapeKeyboardSignalAge = TimeSpan.FromSeconds(2);
    private readonly OnshapeKeyboardMotion _onshapeKeyboardMotion = new();
    // Research-only switch, never set by the installer or the profile editor.
    // The browser-facing adapter is not implemented or released yet.
    private readonly OnshapeMotionPipeClient? _onshapeResearchPipe =
        Environment.GetCommandLineArgs().Skip(1).Contains(
            "--research-onshape-native-ipc", StringComparer.Ordinal)
            ? new OnshapeMotionPipeClient() : null;

    private void LoadOnshapeKeyboardMode(ProfileDefinition profile)
    {
        _loadingEditor = true;
        var isOnshape = string.Equals(profile.WebOrigin, OnshapeDefaults.Origin,
            StringComparison.OrdinalIgnoreCase);
        OnshapeKeyboardPanel.Visibility = isOnshape ? Visibility.Visible : Visibility.Collapsed;
        OnshapeKeyboardCheck.IsChecked = isOnshape && profile.OnshapeKeyboardMotionEnabled;
        _loadingEditor = false;
    }

    private void OnshapeKeyboardChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingEditor || _editingProfile is null ||
            !string.Equals(_editingProfile.WebOrigin, OnshapeDefaults.Origin,
                StringComparison.OrdinalIgnoreCase)) return;
        _editingProfile.OnshapeKeyboardMotionEnabled = OnshapeKeyboardCheck.IsChecked == true;
        _onshapeKeyboardMotion.NextChord(MotionFrame.Zero, false, _buttonClock.Elapsed);
        _dirty = true;
        ShowIntegrationStatus(_integrations.Status);
        UpdateOnshapeSetupNotice();
        MessageStatus.Text = _editingProfile.OnshapeKeyboardMotionEnabled
            ? "Experimental Onshape keyboard navigation enabled; click its model canvas before moving the cap"
            : "Onshape keyboard navigation disabled";
    }

    private void UpdateOnshapeKeyboardMotion(MotionFrame frame, MotionFrame rawFrame)
    {
        var allowed = _activeProfile.OnshapeKeyboardMotionEnabled &&
            string.Equals(_activeProfile.WebOrigin, OnshapeDefaults.Origin,
                StringComparison.OrdinalIgnoreCase) &&
            string.Equals(_activeWebOrigin, OnshapeDefaults.Origin,
                StringComparison.OrdinalIgnoreCase) &&
            _activeBrowserPage is "part-studio" or "assembly" &&
            !_editorPreviewMode && !IsActive && _heldModifiers.Count == 0 &&
            !ShortcutSender.AnyModifierDown();
        if (allowed)
        {
            var verified = _browserTabs.VerifiedKeyboardTarget(GetForegroundWindow(),
                _activeExecutable, OnshapeKeyboardSignalAge);
            allowed = verified is { } target &&
                string.Equals(target.Origin, OnshapeDefaults.Origin,
                    StringComparison.Ordinal) &&
                string.Equals(target.Page, _activeBrowserPage, StringComparison.Ordinal);
        }
        var chord = _onshapeKeyboardMotion.NextChord(frame, allowed,
            _buttonClock.Elapsed, rawFrame);
        if (chord is null) return;
        if (ShortcutSender.AnyModifierDown())
        {
            _onshapeKeyboardMotion.NextChord(MotionFrame.Zero, false, _buttonClock.Elapsed);
            return;
        }
        _ = ShortcutSender.Send(chord);
    }

    private void UpdateOnshapeResearchMotion(MotionFrame frame)
    {
        if (_onshapeResearchPipe is null) return;
        if (TryGetOnshapeResearchTarget(frame, out var target))
            _onshapeResearchPipe.Publish(target);
        else _onshapeResearchPipe.Revoke();
    }

    private void CheckOnshapeResearchOwnership()
    {
        if (_onshapeResearchPipe is null) return;
        if (!TryGetOnshapeResearchTarget(MotionFrame.Zero, out _))
            _onshapeResearchPipe.Revoke();
    }

    private bool TryGetOnshapeResearchTarget(MotionFrame frame,
        out OnshapeMotionTarget target)
    {
        target = default;
        if (_input?.IsConnected != true || _shutdownStarted ||
            _activeProfile.OnshapeKeyboardMotionEnabled ||
            !string.Equals(_activeProfile.WebOrigin, OnshapeDefaults.Origin,
                StringComparison.Ordinal) ||
            !string.Equals(_activeWebOrigin, OnshapeDefaults.Origin,
                StringComparison.Ordinal) ||
            _activeBrowserPage is not ("part-studio" or "assembly") ||
            _editorPreviewMode || IsActive || _activeExecutable is null)
            return false;

        var window = GetForegroundWindow();
        var verified = _browserTabs.VerifiedTarget(window, _activeExecutable,
            OnshapeKeyboardSignalAge);
        if (verified is not { } browser ||
            !string.Equals(browser.Origin, OnshapeDefaults.Origin,
                StringComparison.Ordinal) ||
            !string.Equals(browser.Page, _activeBrowserPage,
                StringComparison.Ordinal)) return false;

        var browserName = Path.GetFileName(_activeExecutable).ToLowerInvariant();
        var root = BrowserTabSignalMonitor.RootWindow(window);
        if (!BrowserTabSignal.IsBrowser(browserName) || root <= 0) return false;
        target = new OnshapeMotionTarget(_activeBrowserPage, browserName,
            (long)root, frame);
        return true;
    }
}
