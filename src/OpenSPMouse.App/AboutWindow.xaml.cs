using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Navigation;

namespace OpenSPMouse.App;

public partial class AboutWindow : Window
{
    private sealed record Notice(string Name, string InstalledPath,
        string? SourcePath = null, string? OnlineReference = null);

    private static readonly Notice[] Notices =
    [
        new("OpenSPMouse · GPL-3.0-only", "LICENSE", "LICENSE",
            "https://github.com/hummelm10/openSPMouse/blob/main/LICENSE"),
        new(".NET/WPF · license map", "licenses/DOTNET-NOTICE.txt",
            "packaging/DOTNET-NOTICE.txt",
            "https://github.com/dotnet/core/blob/main/license-information-windows.md"),
        new(".NET · library license", "licenses/DotNet-Library-LICENSE.txt", null,
            "https://dotnet.microsoft.com/en-us/dotnet_library_license.htm"),
        new(".NET · MIT license", "licenses/DotNet-MIT-LICENSE.txt",
            "packaging/DotNet-MIT-LICENSE.txt",
            "https://github.com/dotnet/runtime/blob/v10.0.16/LICENSE.TXT"),
        new(".NET · third-party notices", "licenses/DotNet-ThirdPartyNotices.txt"),
        new("Zadig/libwdi · notice", "lcd-setup/Zadig-NOTICE.txt",
            "packaging/Zadig-NOTICE.txt",
            "https://github.com/pbatard/libwdi/releases/tag/v1.5.1")
    ];

    public AboutWindow()
    {
        InitializeComponent();
        NoticeList.ItemsSource = Notices;
        NoticeList.SelectedIndex = 0;
    }

    private void NoticeList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (NoticeList.SelectedItem is not Notice selected) return;
        var path = FindNotice(selected);
        if (path is null)
        {
            NoticeText.Text = "This notice is included in the installed OpenSPMouse package. " +
                "It is not present in this development build." +
                (selected.OnlineReference is null ? string.Empty :
                    "\n\nOfficial reference: " + selected.OnlineReference);
            NoticeLocation.Text = "Notice file unavailable in this build.";
            return;
        }

        try
        {
            NoticeText.Text = File.ReadAllText(path);
            NoticeLocation.Text = path;
            NoticeText.ScrollToHome();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            NoticeText.Text = "Could not read the notice: " + ex.Message;
            NoticeLocation.Text = path;
        }
    }

    private static string? FindNotice(Notice notice)
    {
        var installed = Path.Combine(AppContext.BaseDirectory, notice.InstalledPath);
        if (File.Exists(installed)) return installed;
        if (notice.SourcePath is null) return null;

        // A source build has no installer payload; show the checked-in notice.
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory);
             directory is not null; directory = directory.Parent)
        {
            var source = Path.Combine(directory.FullName, notice.SourcePath);
            if (File.Exists(source)) return source;
        }
        return null;
    }

    private void Link_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(e.Uri.AbsoluteUri) { UseShellExecute = true }); }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(this, "Could not open the link: " + ex.Message,
                "OpenSPMouse", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        e.Handled = true;
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();
}
