using System.Diagnostics;
using System.Windows;

namespace OpenSPMouse.App;

public partial class MainWindow
{
    private readonly WindowsStartupRegistration _startupRegistration = new();
    private bool _loadingLaunchSettings;

    public bool StartMinimizedToTray => _loadError is null && _profiles.StartMinimizedToTray;

    private void LoadLaunchSettings()
    {
        _loadingLaunchSettings = true;
        try
        {
            StartWithWindowsCheck.IsChecked = _profiles.StartWithWindows;
            StartMinimizedCheck.IsChecked = _profiles.StartMinimizedToTray;
            StartWithWindowsCheck.IsEnabled = _loadError is null;
            StartMinimizedCheck.IsEnabled = _loadError is null;
        }
        finally { _loadingLaunchSettings = false; }

        if (_loadError is not null)
            StartupRegistrationStatus.Text = "Repair the profile file before changing launch preferences.";
    }

    private void ApplyStartupRegistration()
    {
        if (_loadError is not null) return;
        try
        {
            var executable = Environment.ProcessPath ??
                throw new InvalidOperationException("The OpenSPMouse executable path is unavailable.");
            _startupRegistration.SetEnabled(_profiles.StartWithWindows, executable);
            StartupRegistrationStatus.Text = _profiles.StartWithWindows
                ? "OpenSPMouse will start for this Windows user at sign-in."
                : "OpenSPMouse will not start automatically.";
        }
        catch (Exception ex)
        {
            StartupRegistrationStatus.Text = "Windows startup setting could not be applied: " + ex.Message;
            MessageStatus.Text = StartupRegistrationStatus.Text;
        }
    }

    private void LaunchSettingsChanged(object sender, RoutedEventArgs e)
    {
        if (_loadingLaunchSettings || _loadError is not null) return;
        var startWithWindows = StartWithWindowsCheck.IsChecked == true;
        var startMinimized = StartMinimizedCheck.IsChecked == true;
        if (_profiles.StartWithWindows == startWithWindows &&
            _profiles.StartMinimizedToTray == startMinimized) return;

        SaveCurrentEditor();
        _profiles.StartWithWindows = startWithWindows;
        _profiles.StartMinimizedToTray = startMinimized;
        _dirty = true;
        SaveProfiles();
        if (_dirty)
        {
            StartupRegistrationStatus.Text = "Launch preferences could not be saved.";
            return;
        }
        ApplyStartupRegistration();
    }

    private void LcdSetup_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var start = LcdSetupGuideLauncher.CreateStartInfo(AppContext.BaseDirectory);
            if (start is null)
            {
                MessageStatus.Text = "LCD setup is available in the installed release.";
                return;
            }
            Process.Start(start);
            MessageStatus.Text = "LCD setup opened; OpenSPMouse will reconnect after setup.";
        }
        catch (Exception ex) { MessageStatus.Text = "Could not open LCD setup: " + ex.Message; }
    }
}
