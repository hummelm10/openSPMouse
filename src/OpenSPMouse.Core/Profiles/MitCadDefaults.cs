namespace OpenSPMouse.Core.Profiles;

/// <summary>
/// Editable stock function keys for MitCad's live ui_command registry.
/// IDs were read from the installed MitCad 0.89.0 MCP command catalogue;
/// commands that need geometry may open an expected selection prompt.
/// </summary>
internal static class MitCadDefaults
{
    internal sealed record Tool(string Label, string CommandId, string IconSlug);

    internal static readonly Tool[] Taps =
    [
        new("Create Sketch", "sketch.create", "create-sketch"),
        new("Extrude", "solid.extrude", "extrude"),
        new("Revolve", "solid.revolve", "revolve"),
        new("Fillet", "solid.fillet", "fillet"),
        new("Hole", "solid.hole", "hole")
    ];

    internal static readonly Tool[] Holds =
    [
        new("Press Pull", "solid.press_pull", "press-pull"),
        new("Draft", "solid.draft", "draft"),
        new("Loft", "solid.loft", "loft"),
        new("Chamfer", "solid.chamfer", "chamfer"),
        new("Shell", "solid.shell", "shell")
    ];

    internal static readonly Tool[] SketchTaps =
    [
        new("Line", "sketch.line", "line"),
        new("Rectangle", "sketch.rectangle", "rectangle"),
        new("Circle", "sketch.circle", "circle"),
        new("Dimension", "sketch.dimension", "dimension"),
        new("Project", "sketch.project", "project")
    ];

    internal static readonly Tool[] SketchHolds =
    [
        new("3-Point Arc", "sketch.arc", "arc"),
        new("Slot", "sketch.slot", "slot"),
        new("Trim", "sketch.trim", "trim"),
        new("Offset", "sketch.offset", "offset"),
        new("Mirror", "sketch.mirror", "mirror")
    ];

    internal static ButtonBinding[] Buttons() => CreateButtons(Taps, Holds, "mitcad-tool-");

    internal static ButtonBinding[] SketchButtons() =>
        CreateButtons(SketchTaps, SketchHolds, "mitcad-sketch-");

    private static ButtonBinding[] CreateButtons(Tool[] taps, Tool[] holds,
        string iconPrefix) => Enumerable.Range(0, 5).Select(index =>
        new ButtonBinding
        {
            Key = 13 + index,
            ShortLabel = taps[index].Label,
            ShortIconPath = "builtin:" + iconPrefix + taps[index].IconSlug,
            ShortAction = new ButtonAction
            {
                Kind = ButtonActionKind.AppCommand,
                Value = taps[index].CommandId
            },
            LongLabel = holds[index].Label,
            LongIconPath = "builtin:" + iconPrefix + holds[index].IconSlug,
            LongAction = new ButtonAction
            {
                Kind = ButtonActionKind.AppCommand,
                Value = holds[index].CommandId
            }
        }).ToArray();
}
