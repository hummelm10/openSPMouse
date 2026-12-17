namespace OpenSPMouse.Core.Profiles;

/// <summary>
/// Experimental Part Studio starter using Onshape's published Windows keyboard
/// shortcuts. These keys are editable and some tools depend on the current tab.
/// The profile has no six-axis navigation adapter.
/// </summary>
public static class OnshapeDefaults
{
    public const string Origin = "https://cad.onshape.com";

    public static IReadOnlyList<ButtonBinding> Buttons() =>
    [
        View(2, "Fit", "F", "fit"),
        View(3, "Top", "Shift+5", "top", "Bottom", "Shift+6", "bottom"),
        View(4, "Left", "Shift+3", "left"),
        View(5, "Right", "Shift+4", "right", "Left", "Shift+3", "left"),
        View(6, "Front", "Shift+1", "front", "Back", "Shift+2", "back"),
        View(7, "Bottom", "Shift+6", "bottom"),
        View(8, "Back", "Shift+2", "back"),
        UnassignedRoll(9, "Clockwise roll unavailable"),
        UnassignedRoll(10, "Counterclockwise roll unavailable"),
        View(11, "Isometric", "Shift+7", "iso"),
        View(12, "Isometric", "Shift+7", "iso"),
        Tool(13, "Create Sketch", "Shift+S", "fusion-tool-create-sketch",
            "Undo", "Ctrl+Z", "generic-undo"),
        Tool(14, "Extrude", "Shift+E", "fusion-tool-extrude",
            "Redo", "Ctrl+Y", "generic-redo"),
        Tool(15, "Revolve", "Shift+W", "fusion-tool-revolve",
            "Copy", "Ctrl+C", "generic-copy"),
        Tool(16, "Fillet", "Shift+F", "fusion-tool-fillet",
            "Paste", "Ctrl+V", "generic-paste"),
        Tool(17, "Search tools", "Alt+C", "onshape-search",
            "Shortcut toolbar", "S", "onshape-toolbar")
    ];

    private static ButtonBinding Tool(int key, string shortLabel, string shortcut,
        string shortIcon, string longLabel, string longShortcut, string longIcon) => new()
    {
        Key = key,
        ShortLabel = shortLabel,
        LongLabel = longLabel,
        ShortIconPath = "builtin:" + shortIcon,
        LongIconPath = "builtin:" + longIcon,
        ShortAction = Shortcut(shortcut),
        LongAction = Shortcut(longShortcut)
    };

    private static ButtonBinding View(int key, string label, string shortcut, string icon,
        string longLabel = "", string longShortcut = "", string longIcon = "") => new()
    {
        Key = key,
        ShortLabel = label,
        ShortIconPath = "builtin:fusion-design-" + icon,
        LongLabel = longLabel,
        LongIconPath = longIcon.Length == 0 ? null : "builtin:fusion-design-" + longIcon,
        ShortAction = Shortcut(shortcut),
        LongAction = longShortcut.Length == 0 ? new ButtonAction() : Shortcut(longShortcut)
    };

    private static ButtonBinding UnassignedRoll(int key, string label) => new()
    {
        Key = key,
        ShortLabel = label,
        ShortAction = new ButtonAction(),
        LongAction = new ButtonAction()
    };

    private static ButtonAction Shortcut(string chord) => new()
    {
        Kind = ButtonActionKind.Shortcut,
        Value = chord
    };
}
