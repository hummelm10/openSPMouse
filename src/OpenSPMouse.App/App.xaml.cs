using System.Threading;
using System.Windows;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.App;

public partial class App : System.Windows.Application
{
    private Mutex? _instanceMutex;
    private bool _ownsMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var installerRequest = InstallerLaunchSettings.IsRequest(e.Args);
        _instanceMutex = new Mutex(initiallyOwned: true, name: @"Local\OpenSPMouse", createdNew: out _ownsMutex);
        if (!_ownsMutex)
        {
            if (!installerRequest)
                System.Windows.MessageBox.Show("OpenSPMouse is already running. Open it from the notification area.",
                    "OpenSPMouse", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown(installerRequest ? 2 : 0);
            return;
        }

        if (installerRequest)
        {
            try
            {
                var settings = InstallerLaunchSettings.Parse(e.Args);
                settings.Apply(new ProfileStore(), new WindowsStartupRegistration(),
                    Environment.ProcessPath ?? throw new InvalidOperationException(
                        "The OpenSPMouse executable path is unavailable."));
                Shutdown(0);
            }
            catch (Exception ex)
            {
                System.Windows.MessageBox.Show("The installer could not save launch preferences: " + ex.Message +
                    "\n\nYou can set them later in OpenSPMouse's App settings tab.",
                    "OpenSPMouse setup", MessageBoxButton.OK, MessageBoxImage.Warning);
                Shutdown(1);
            }
            return;
        }

        var window = new MainWindow();
        MainWindow = window;
        if (window.StartMinimizedToTray)
        {
            // The Loaded event creates the tray icon and then hides this
            // initially minimized window before a desktop surface is shown.
            window.ShowActivated = false;
            window.ShowInTaskbar = false;
            window.WindowState = WindowState.Minimized;
        }
        window.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_ownsMutex) _instanceMutex?.ReleaseMutex();
        _instanceMutex?.Dispose();
        base.OnExit(e);
    }
}
