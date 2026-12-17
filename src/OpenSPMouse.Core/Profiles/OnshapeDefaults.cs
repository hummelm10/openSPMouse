namespace OpenSPMouse.Core.Profiles;

/// <summary>
/// Experimental Onshape starters using its published Windows keyboard shortcuts.
/// The main page is Part Studio for compatibility with existing saved mappings.
/// Assembly and Drawing are selected manually until an approved context signal exists.
/// </summary>
public static class OnshapeDefaults
{
    public const string Origin = "https://cad.onshape.com";
    public const string AssemblyContextId = "onshape.assembly";
    public const string DrawingContextId = "onshape.drawing";

    public static IReadOnlyList<ProfileContextDefinition> Contexts() =>
    [
        new() { Id = AssemblyContextId, Name = "Assembly", Buttons = AssemblyButtons().ToList() },
        new() { Id = DrawingContextId, Name = "Drawing", Buttons = DrawingButtons().ToList() }
    ];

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

    public static IReadOnlyList<ButtonBinding> AssemblyButtons() =>
    [
        Tool(13, "Insert", "I", "fusion-tool-insert-component",
            "Search tools", "Alt+C", "onshape-search"),
        Tool(14, "Fasten mate", "M", "fusion-tool-joint",
            "Mate connector", "Ctrl+M", "fusion-tool-joint-origin"),
        Tool(15, "Show mates", "J", "fusion-tool-as-built-joint",
            "Show mates mode", "H", "fusion-tool-rigid-group"),
        Tool(16, "Snap mode", "Shift+S", "fusion-tool-align",
            "Shortcut toolbar", "S", "onshape-toolbar"),
        Tool(17, "Undo", "Ctrl+Z", "generic-undo",
            "Redo", "Ctrl+Y", "generic-redo")
    ];

    public static IReadOnlyList<ButtonBinding> DrawingButtons() =>
    [
        // The dedicated base views are 3D commands. A Drawing should never
        // inherit them from the Part Studio page and send unrelated shortcuts.
        NoDrawingView(2), NoDrawingView(3), NoDrawingView(4),
        NoDrawingView(5), NoDrawingView(6), NoDrawingView(7),
        NoDrawingView(8), NoDrawingView(11), NoDrawingView(12),
        Tool(13, "Note", "N", "solidcraft-tab-note-add",
            "Diameter", "Shift+D", "fusion-sketch-circle"),
        Tool(14, "Dimension", "D", "fusion-sketch-dimension",
            "Radial dim", "Shift+R", "fusion-tool-sketch-arc"),
        Tool(15, "Projected view", "P", "fusion-design-front",
            "Update views", "Ctrl+Q", "fusion-tool-compute-all"),
        Tool(16, "Previous sheet", "PageUp", "fusion-design-left",
            "First sheet", "Home", "fusion-design-top"),
        Tool(17, "Next sheet", "PageDown", "fusion-design-right",
            "Last sheet", "End", "fusion-design-bottom")
    ];

    private static ButtonBinding NoDrawingView(int key) => new()
    {
        Key = key,
        ShortLabel = "3D view unavailable",
        ShortAction = new ButtonAction(),
        LongAction = new ButtonAction()
    };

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
