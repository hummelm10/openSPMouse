using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows.Automation;

namespace OpenSPMouse.App.Integrations;

/// <summary>
/// Reads MitCad's selected ribbon tab through the standard Windows accessibility
/// interface. This does not activate tabs or send input to MitCad.
/// </summary>
internal static class MitCadTabDetector
{
    private const string RibbonTabIdSuffix = ".ribbon.ribbonPanel.ribbonTabRow.QTabBar";

    [DllImport("user32.dll")]
    private static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint window, out uint processId);

    internal static MitCadTabSelection ReadSelectedTab()
    {
        try
        {
            var windowHandle = GetForegroundWindow();
            if (windowHandle == 0) return default;
            GetWindowThreadProcessId(windowHandle, out var processId);
            if (processId == 0) return default;
            using var process = Process.GetProcessById(checked((int)processId));
            if (!process.ProcessName.Equals("MitCad", StringComparison.OrdinalIgnoreCase))
                return default;

            var window = AutomationElement.FromHandle(windowHandle);
            var tabs = window.FindAll(TreeScope.Descendants,
                new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Tab));
            foreach (AutomationElement tab in tabs)
            {
                if (!tab.Current.AutomationId.EndsWith(RibbonTabIdSuffix,
                    StringComparison.Ordinal)) continue;
                var items = tab.FindAll(TreeScope.Children,
                    new PropertyCondition(AutomationElement.ControlTypeProperty,
                        ControlType.TabItem));
                var candidates = new List<(string Name, bool IsSelected)>();
                foreach (AutomationElement item in items)
                {
                    if (item.TryGetCurrentPattern(SelectionItemPattern.Pattern,
                        out var pattern))
                        candidates.Add((item.Current.Name,
                            ((SelectionItemPattern)pattern).Current.IsSelected));
                }
                return FromTabs(candidates);
            }
        }
        catch (Exception ex) when (ex is COMException or ElementNotAvailableException or
            InvalidOperationException or ArgumentException or Win32Exception or
            UnauthorizedAccessException or OverflowException)
        {
            // MitCad may be rebuilding its Qt ribbon, or changing windows.
        }
        return default;
    }

    /// <summary>
    /// An unavailable tab keeps the last page during a transient ribbon rebuild.
    /// A selected tab outside the six design paradigms deliberately clears it.
    /// Sketch is handled by MCP state, so it also preserves the preceding tab.
    /// </summary>
    internal static MitCadTabSelection FromTabs(
        IEnumerable<(string Name, bool IsSelected)> tabs)
    {
        var selected = tabs.Where(tab => tab.IsSelected).Take(2).ToArray();
        if (selected.Length != 1 || string.IsNullOrWhiteSpace(selected[0].Name) ||
            selected[0].Name.Equals("Sketch", StringComparison.OrdinalIgnoreCase))
            return default;

        var context = selected[0].Name.Trim().ToLowerInvariant() switch
        {
            "solid" => "mitcad.tab.solid",
            "surface" => "mitcad.tab.surface",
            "sheet parts" => "mitcad.tab.sheetparts",
            "assembly" => "mitcad.tab.assembly",
            "build" => "mitcad.tab.build",
            "manage" => "mitcad.tab.manage",
            _ => string.Empty
        };
        return new MitCadTabSelection(true, context);
    }
}

internal readonly record struct MitCadTabSelection(bool HasSelectedTab, string Context);
