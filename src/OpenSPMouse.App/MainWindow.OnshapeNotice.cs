using System.Diagnostics;
using System.IO;
using System.Security;
using System.Text.Json;
using System.Windows;
using System.Windows.Navigation;
using Microsoft.Win32;
using OpenSPMouse.Core.Profiles;

namespace OpenSPMouse.App;

public partial class MainWindow
{
    private const string OnshapeSetupGuideUrl =
        "https://github.com/hummelm10/openSPMouse/blob/main/experiments/onshape-browser/README.md";

    private void UpdateOnshapeSetupNotice()
    {
        var editingOnshape = string.Equals(_editingProfile?.WebOrigin,
            OnshapeDefaults.Origin, StringComparison.OrdinalIgnoreCase);
        var activeOnshape = string.Equals(_activeWebOrigin, OnshapeDefaults.Origin,
            StringComparison.OrdinalIgnoreCase);
        if (!editingOnshape && !activeOnshape)
        {
            OnshapeSetupNotice.Visibility = Visibility.Collapsed;
            return;
        }

        if (activeOnshape)
        {
            var keyboard = _activeProfile.OnshapeKeyboardMotionEnabled;
            OnshapeSetupNoticeTitle.Text = keyboard
                ? "Onshape keyboard cap navigation · experimental"
                : "Onshape shortcuts active · experimental";
            OnshapeSetupNoticeText.Text = keyboard
                ? "The focused Onshape document is connected. Click its graphics canvas to arm limited keyboard navigation on a saved Part Studio or Assembly page. Editing fields and browser controls suspend it. Roll and simultaneous six-axis motion are unavailable."
                : "The focused Onshape document is connected. Label each tab once from " +
                  "the browser extension icon to follow its page; unlabeled tabs use " +
                  "the page selected in Buttons. Six-axis cap navigation is unavailable.";
        }
        else if (HasOnshapeNativeHostRegistration())
        {
            OnshapeSetupNoticeTitle.Text = "Waiting for an Onshape document";
            OnshapeSetupNoticeText.Text =
                "The browser host is registered, but no focused Onshape document is " +
                "connected. Open one in the Chrome/Edge profile with the extension. " +
                "The pages are editable; six-axis cap navigation is unavailable.";
        }
        else
        {
            OnshapeSetupNoticeTitle.Text = "Onshape browser bridge not installed";
            OnshapeSetupNoticeText.Text =
                "This installer includes editable Onshape shortcut pages, but not the " +
                "browser extension or native host. Set up that separate experimental " +
                "bridge to activate them. Six-axis cap navigation is unavailable.";
        }
        OnshapeSetupNotice.Visibility = Visibility.Visible;
    }

    private static bool HasOnshapeNativeHostRegistration()
    {
        foreach (var browser in new[] { "Google\\Chrome", "Microsoft\\Edge" })
        {
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(
                    $"Software\\{browser}\\NativeMessagingHosts\\com.openspmouse.browser_target");
                if (key?.GetValue(null) is string path && HostManifestIsReady(path)) return true;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException)
            {
                // Keep the notice useful when registry inspection is restricted.
            }
        }
        return false;
    }

    private static bool HostManifestIsReady(string path)
    {
        try
        {
            using var manifest = JsonDocument.Parse(File.ReadAllText(path));
            var root = manifest.RootElement;
            return root.TryGetProperty("name", out var name) &&
                name.GetString() == "com.openspmouse.browser_target" &&
                root.TryGetProperty("path", out var executable) &&
                executable.ValueKind == JsonValueKind.String &&
                File.Exists(executable.GetString()) &&
                root.TryGetProperty("allowed_origins", out var origins) &&
                origins.ValueKind == JsonValueKind.Array &&
                origins.EnumerateArray().Any(origin =>
                    origin.ValueKind == JsonValueKind.String &&
                    origin.GetString()?.StartsWith("chrome-extension://",
                        StringComparison.Ordinal) == true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or
            SecurityException or JsonException or InvalidOperationException or
            ArgumentException or NotSupportedException)
        {
            return false;
        }
    }

    private void OnshapeSetupGuide_RequestNavigate(object sender, RequestNavigateEventArgs e)
    {
        try { Process.Start(new ProcessStartInfo(OnshapeSetupGuideUrl) { UseShellExecute = true }); }
        catch (Exception ex) { MessageStatus.Text = "Could not open Onshape setup guide: " + ex.Message; }
        e.Handled = true;
    }
}
