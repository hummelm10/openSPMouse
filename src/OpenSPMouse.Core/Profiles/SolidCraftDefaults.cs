namespace OpenSPMouse.Core.Profiles;

/// <summary>
/// Starter commands from the SolidCraft 0.65.0 command registry. The control
/// channel starts these as UI tools; a feature is not committed until its dialog
/// is confirmed in SolidCraft. Icons are original OpenSPMouse artwork.
/// </summary>
internal static class SolidCraftDefaults
{
    internal sealed record Tool(string Label, string CommandId, string Icon);

    internal static readonly Tool[] SolidTaps =
    [
        T("Create Sketch", "sketch.create", "mitcad-tool-create-sketch"),
        T("Extrude", "solid.extrude", "mitcad-tool-extrude"),
        T("Revolve", "solid.revolve", "mitcad-tool-revolve"),
        T("Fillet", "solid.fillet", "mitcad-tool-fillet"),
        T("Hole", "solid.hole", "mitcad-tool-hole")
    ];

    internal static readonly Tool[] SolidHolds =
    [
        T("Press Pull", "solid.press_pull", "mitcad-tool-press-pull"),
        T("Sweep", "solid.sweep", "fusion-tool-sweep"),
        T("Loft", "solid.loft", "mitcad-tool-loft"),
        T("Chamfer", "solid.chamfer", "mitcad-tool-chamfer"),
        T("Shell", "solid.shell", "mitcad-tool-shell")
    ];

    internal static readonly Tool[] SurfaceTaps =
    [
        T("Create Sketch", "sketch.create", "mitcad-tool-create-sketch"),
        T("Extrude", "surface.extrude", "fusion-tool-surface-extrude"),
        T("Revolve", "surface.revolve", "fusion-tool-surface-revolve"),
        T("Sweep", "surface.sweep", "fusion-tool-surface-sweep"),
        T("Loft", "surface.loft", "fusion-tool-surface-loft")
    ];

    internal static readonly Tool[] SurfaceHolds =
    [
        T("Patch", "surface.patch", "fusion-tool-surface-patch"),
        T("Ruled", "surface.ruled", "fusion-tool-surface-ruled"),
        T("Offset", "surface.offset", "fusion-tool-surface-offset"),
        T("Trim", "surface.trim", "fusion-tool-surface-trim"),
        T("Stitch", "surface.stitch", "fusion-tool-surface-stitch")
    ];

    internal static readonly Tool[] SketchTaps =
    [
        T("Line", "sketch.line", "mitcad-sketch-line"),
        T("Rectangle", "sketch.rectangle.two_point", "mitcad-sketch-rectangle"),
        T("Circle", "sketch.circle.center", "mitcad-sketch-circle"),
        T("Dimension", "sketch.dimension", "mitcad-sketch-dimension"),
        T("Project", "sketch.project", "mitcad-sketch-project")
    ];

    internal static readonly Tool[] SketchHolds =
    [
        T("3-Point Arc", "sketch.arc.three_point", "mitcad-sketch-arc"),
        T("Slot", "sketch.slot.center_to_center", "mitcad-sketch-slot"),
        T("Trim", "sketch.trim", "mitcad-sketch-trim"),
        T("Offset", "sketch.offset", "mitcad-sketch-offset"),
        T("Mirror", "sketch.mirror", "mitcad-sketch-mirror")
    ];

    internal static ButtonBinding[] SolidButtons() => CreateButtons(SolidTaps, SolidHolds);
    internal static ButtonBinding[] SurfaceButtons() => CreateButtons(SurfaceTaps, SurfaceHolds);
    internal static ButtonBinding[] SketchButtons() => CreateButtons(SketchTaps, SketchHolds);

    internal static ButtonBinding[] PreviousSurfaceButtons() => CreateButtons(
    [
        T("Extrude", "surface.extrude", "fusion-tool-surface-extrude"),
        T("Revolve", "surface.revolve", "fusion-tool-surface-revolve"),
        T("Sweep", "surface.sweep", "fusion-tool-surface-sweep"),
        T("Loft", "surface.loft", "fusion-tool-surface-loft"),
        T("Patch", "surface.patch", "fusion-tool-surface-patch")
    ],
    [
        T("Ruled", "surface.ruled", "fusion-tool-surface-ruled"),
        T("Offset", "surface.offset", "fusion-tool-surface-offset"),
        T("Trim", "surface.trim", "fusion-tool-surface-trim"),
        T("Stitch", "surface.stitch", "fusion-tool-surface-stitch"),
        T("Unstitch", "surface.unstitch", "fusion-tool-surface-unstitch")
    ]);

    private static ButtonBinding[] CreateButtons(Tool[] taps, Tool[] holds)
    {
        if (taps.Length != 5 || holds.Length != 5)
            throw new InvalidOperationException("A SolidCraft page needs five tap and hold tools.");
        return Enumerable.Range(0, 5).Select(index => new ButtonBinding
        {
            Key = 13 + index,
            ShortLabel = taps[index].Label,
            ShortIconPath = "builtin:" + taps[index].Icon,
            ShortAction = new ButtonAction
            {
                Kind = ButtonActionKind.AppCommand,
                Value = taps[index].CommandId
            },
            LongLabel = holds[index].Label,
            LongIconPath = "builtin:" + holds[index].Icon,
            LongAction = new ButtonAction
            {
                Kind = ButtonActionKind.AppCommand,
                Value = holds[index].CommandId
            }
        }).ToArray();
    }

    private static Tool T(string label, string commandId, string icon) =>
        new(label, commandId, icon);
}
