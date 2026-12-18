using System.Windows;
using OpenSPMouse.App.Integrations;
using OpenSPMouse.Core;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.App;

public partial class MainWindow
{
    private static readonly TimeSpan OnshapeKeyboardSignalAge = TimeSpan.FromSeconds(2);
    private readonly OnshapeKeyboardMotion _onshapeKeyboardMotion = new();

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
}
