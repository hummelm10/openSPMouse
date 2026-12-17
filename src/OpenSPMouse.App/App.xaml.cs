using System.Threading;
using System.Windows;

namespace OpenSPMouse.App;

public partial class App : System.Windows.Application
{
    private Mutex? _instanceMutex;
    private bool _ownsMutex;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        _instanceMutex = new Mutex(initiallyOwned: true, name: @"Local\OpenSPMouse", createdNew: out _ownsMutex);
        if (!_ownsMutex)
        {
            System.Windows.MessageBox.Show("OpenSPMouse is already running. Open it from the notification area.",
                "OpenSPMouse", MessageBoxButton.OK, MessageBoxImage.Information);
            Shutdown();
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
