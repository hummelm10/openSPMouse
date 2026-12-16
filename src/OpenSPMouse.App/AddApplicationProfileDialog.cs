using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using Button = System.Windows.Controls.Button;
using ComboBox = System.Windows.Controls.ComboBox;
using TextBox = System.Windows.Controls.TextBox;

namespace OpenSPMouse.App;

/// <summary>Lets users identify an app by its running window or its executable.</summary>
internal sealed class AddApplicationProfileDialog : Window
{
    private readonly ComboBox _runningApps = new() { DisplayMemberPath = nameof(RunningApp.DisplayName) };
    private readonly TextBox _executablePath = new() { IsReadOnly = true, TextWrapping = TextWrapping.Wrap };
    private readonly TextBox _typedExecutable = new();
    private readonly TextBox _profileName = new();
    private readonly Button _add = new() { Content = "Add profile", IsDefault = true, IsEnabled = false };
    private string? _selectedExecutable;
    private string? _selectedPathOrName;

    internal string ExecutableName => _selectedExecutable!;
    internal string ExecutablePathOrName => _selectedPathOrName!;
    internal string ProfileName => _profileName.Text.Trim();

    internal AddApplicationProfileDialog()
    {
        Title = "Add application profile";
        Width = 650;
        Height = 510;
        MinWidth = 560;
        MinHeight = 470;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;

        var root = new DockPanel { Margin = new Thickness(18) };
        Content = root;
        var actions = new StackPanel
        {
            Orientation = System.Windows.Controls.Orientation.Horizontal,
            HorizontalAlignment = System.Windows.HorizontalAlignment.Right
        };
        DockPanel.SetDock(actions, Dock.Bottom);
        root.Children.Add(actions);
        var cancel = new Button { Content = "Cancel", IsCancel = true, MinWidth = 90, Margin = new Thickness(5) };
        _add.MinWidth = 110;
        _add.Margin = new Thickness(5);
        _add.Click += (_, _) =>
        {
            if (_selectedExecutable is not null && !string.IsNullOrWhiteSpace(_profileName.Text))
                DialogResult = true;
        };
        actions.Children.Add(cancel);
        actions.Children.Add(_add);

        var content = new StackPanel();
        root.Children.Add(content);
        content.Children.Add(new TextBlock
        {
            Text = "Choose a running application, browse to its .exe, or enter a name for an app installed later.",
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            Margin = new Thickness(0, 0, 0, 12)
        });
        content.Children.Add(new TextBlock { Text = "Running applications", Margin = new Thickness(0, 0, 0, 4) });
        var runningRow = new DockPanel();
        content.Children.Add(runningRow);
        var refresh = new Button { Content = "Refresh", MinWidth = 80, Margin = new Thickness(7, 0, 0, 0) };
        refresh.Click += (_, _) => RefreshRunningApps();
        DockPanel.SetDock(refresh, Dock.Right);
        runningRow.Children.Add(refresh);
        _runningApps.MinWidth = 430;
        _runningApps.SelectionChanged += (_, _) =>
        {
            if (_runningApps.SelectedItem is RunningApp app)
                SelectExecutable(app.PathOrName, app.SuggestedName);
        };
        runningRow.Children.Add(_runningApps);

        var browse = new Button { Content = "Browse for executable…", Margin = new Thickness(0, 10, 0, 10) };
        browse.Click += (_, _) =>
        {
            var picker = new Microsoft.Win32.OpenFileDialog
            {
                Filter = "Applications (*.exe)|*.exe",
                Title = "Select the application's executable",
                CheckFileExists = true
            };
            if (picker.ShowDialog(this) == true)
            {
                _runningApps.SelectedItem = null;
                SelectExecutable(picker.FileName, SuggestedName(picker.FileName));
            }
        };
        content.Children.Add(browse);
        content.Children.Add(new TextBlock
        {
            Text = "App not installed? Enter its executable name (for example, FutureCad.exe)",
            Margin = new Thickness(0, 0, 0, 4)
        });
        var typedRow = new DockPanel();
        content.Children.Add(typedRow);
        var useName = new Button { Content = "Use name", MinWidth = 90, Margin = new Thickness(7, 0, 0, 0) };
        useName.Click += (_, _) =>
        {
            try
            {
                var executable = ApplicationProfileRegistration.NormalizeExecutable(_typedExecutable.Text);
                if (Path.IsPathFullyQualified(executable))
                    throw new ArgumentException("Enter only the .exe name here; use Browse for a full path.");
                _runningApps.SelectedItem = null;
                SelectExecutable(executable, SuggestedName(executable));
            }
            catch (ArgumentException error)
            {
                System.Windows.MessageBox.Show(this, error.Message, "Invalid executable name", MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        };
        DockPanel.SetDock(useName, Dock.Right);
        typedRow.Children.Add(useName);
        _typedExecutable.TextChanged += (_, _) =>
        {
            _selectedExecutable = null;
            _selectedPathOrName = null;
            _add.IsEnabled = false;
            _executablePath.Text = "Click Use name to confirm the executable name.";
        };
        typedRow.Children.Add(_typedExecutable);
        content.Children.Add(new TextBlock { Text = "Selected executable", Margin = new Thickness(0, 0, 0, 4) });
        _executablePath.MinHeight = 48;
        _executablePath.Text = "Choose an application above.";
        content.Children.Add(_executablePath);
        content.Children.Add(new TextBlock { Text = "Profile name", Margin = new Thickness(0, 12, 0, 4) });
        _profileName.TextChanged += (_, _) =>
            _add.IsEnabled = _selectedExecutable is not null && !string.IsNullOrWhiteSpace(_profileName.Text);
        content.Children.Add(_profileName);
        content.Children.Add(new TextBlock
        {
            Text = "The name is shown in OpenSPMouse. When the full executable path is available, this profile applies to that copy of the app. If Windows hides the path, the .exe name is used. Other CAD applications need a named adapter for six-axis navigation.",
            TextWrapping = TextWrapping.Wrap,
            Foreground = System.Windows.Media.Brushes.DimGray,
            Margin = new Thickness(0, 13, 0, 0)
        });
        RefreshRunningApps();
    }

    private void RefreshRunningApps()
    {
        _runningApps.ItemsSource = RunningApp.FindVisible();
    }

    private void SelectExecutable(string pathOrName, string suggestedName)
    {
        var name = Path.GetFileName(pathOrName);
        if (!name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return;
        _selectedExecutable = name;
        _selectedPathOrName = pathOrName;
        _executablePath.Text = Path.IsPathRooted(pathOrName)
            ? pathOrName
            : $"{name} (matches this executable name wherever the app is installed)";
        _profileName.Text = suggestedName;
        _add.IsEnabled = !string.IsNullOrWhiteSpace(_profileName.Text);
    }

    private static string SuggestedName(string pathOrName)
    {
        var baseName = Path.GetFileNameWithoutExtension(pathOrName);
        if (baseName.Contains("fusion", StringComparison.OrdinalIgnoreCase)) return "Autodesk Fusion";
        if (baseName.Contains("mitcad", StringComparison.OrdinalIgnoreCase)) return "MitCad";
        if (baseName.Contains("solidcraft", StringComparison.OrdinalIgnoreCase)) return "SolidCraft";
        if (Path.IsPathRooted(pathOrName))
        {
            try
            {
                var product = FileVersionInfo.GetVersionInfo(pathOrName).ProductName;
                if (!string.IsNullOrWhiteSpace(product)) return product.Trim();
            }
            catch (Exception) { }
        }
        return baseName;
    }

    private sealed record RunningApp(string DisplayName, string PathOrName, string SuggestedName)
    {
        internal static IReadOnlyList<RunningApp> FindVisible()
        {
            var apps = new List<RunningApp>();
            Process[] processes;
            try { processes = Process.GetProcesses(); }
            catch (Exception) { return apps; }
            foreach (var process in processes)
            {
                using (process)
                {
                    try
                    {
                        if (process.Id == Environment.ProcessId ||
                            string.IsNullOrWhiteSpace(process.MainWindowTitle)) continue;
                        string path;
                        try { path = process.MainModule?.FileName ?? process.ProcessName + ".exe"; }
                        catch (Exception) { path = process.ProcessName + ".exe"; }
                        var executable = Path.GetFileName(path);
                        if (!executable.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                        var title = process.MainWindowTitle.Trim();
                        if (title.Length > 65) title = title[..65] + "…";
                        var location = Path.IsPathFullyQualified(path)
                            ? $" [{Path.GetDirectoryName(path)}]"
                            : string.Empty;
                        apps.Add(new RunningApp($"{executable} — {title}{location}", path,
                            AddApplicationProfileDialog.SuggestedName(path)));
                    }
                    catch (Exception) { /* A process can exit while the list is read. */ }
                }
            }
            return apps.DistinctBy(app => app.PathOrName,
                    StringComparer.OrdinalIgnoreCase)
                .OrderBy(app => app.DisplayName, StringComparer.OrdinalIgnoreCase).ToArray();
        }
    }
}
