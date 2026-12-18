using System.Windows;

namespace OpenSPMouse.App;

public partial class MainWindow
{
    private void About_Click(object sender, RoutedEventArgs e)
    {
        new AboutWindow { Owner = this }.ShowDialog();
    }
}
