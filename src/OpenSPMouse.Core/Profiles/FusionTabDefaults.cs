namespace OpenSPMouse.Core.Profiles;

/// <summary>
/// Starter tool pages for the Design workspace tabs observed through Fusion's
/// public toolbar API. IDs are the lowercase toolbar IDs sent by the add-in.
/// A tool slug is resolved to a fixed native command ID by the private add-in.
/// </summary>
internal static class FusionTabDefaults
{
    internal sealed record Tool(string Label, string Slug);
    internal sealed record Tab(string ToolbarId, string Name, Tool[] Tools)
    {
        public string ContextId => "fusion.tab." + ToolbarId;
    }

    public static readonly Tab[] Tabs =
    [
        new("solidtab", "Solid", Tools(
            ("Create Sketch", "create-sketch"), ("Extrude", "extrude"),
            ("Revolve", "revolve"), ("Fillet", "fillet"), ("Hole", "hole"))),
        new("surfacetab", "Surface", Tools(
            ("Extrude", "surface-extrude"), ("Revolve", "surface-revolve"),
            ("Sweep", "surface-sweep"), ("Loft", "surface-loft"),
            ("Patch", "surface-patch"))),
        new("parameshoutertab", "Mesh", Tools(
            ("Insert Mesh", "insert-mesh"), ("Repair", "mesh-repair"),
            ("Remesh", "mesh-remesh"), ("Reduce", "mesh-reduce"),
            ("Plane Cut", "mesh-plane-cut"))),
        new("formtab", "Form", Tools(
            ("Box", "form-box"), ("Plane", "form-plane"),
            ("Cylinder", "form-cylinder"), ("Edit Form", "edit-form"),
            ("Insert Edge", "form-insert-edge"))),
        new("sheetmetaltab", "Sheet Metal", Tools(
            ("Create Sketch", "create-sketch"), ("Flange", "sheet-flange"),
            ("Hem", "sheet-hem"), ("Lofted Flange", "sheet-loft"),
            ("Fold", "sheet-fold"))),
        new("plastictab", "Plastic", Tools(
            ("Rib", "rib"), ("Web", "web"), ("Shell", "shell"),
            ("Draft", "draft"), ("Fillet", "fillet"))),
        new("assemblytab", "Assembly", Tools(
            ("Insert Component", "insert-component"), ("Joint", "joint"),
            ("As-Built Joint", "as-built-joint"), ("Rigid Group", "rigid-group"),
            ("Motion Study", "motion-study"))),
        new("managetab", "Manage", Tools(("Bill of Materials", "bill-of-materials"))),
        new("toolstab", "Utilities", Tools(
            ("3D Print", "print-3d"), ("Manage Materials", "manage-materials"),
            ("Compute All", "compute-all"), ("Measure", "measure"),
            ("Interference", "interference"))),
        new("pcbtab", "PCB", Tools(
            ("Create PCB", "create-pcb"), ("PCB Profile", "pcb-profile"),
            ("Edit EAGLE Profile", "edit-eagle-profile"),
            ("Move Components", "move-pcb-components"), ("PCB Status", "pcb-status"))),
        new("package3dtab", "Package", Tools(
            ("Move/Copy", "move"), ("Measure", "measure"),
            ("Package Generator", "package-generator"))),
        new("basefeaturesolidtab", "Base Feature Solid", Tools(
            ("Create Sketch", "create-sketch"), ("Extrude", "extrude"),
            ("Revolve", "revolve"), ("Fillet", "fillet"), ("Hole", "hole"))),
        new("basefeaturesurfacetab", "Base Feature Surface", Tools(
            ("Extrude", "surface-extrude"), ("Revolve", "surface-revolve"),
            ("Sweep", "surface-sweep"), ("Loft", "surface-loft"),
            ("Patch", "surface-patch"))),
        // The add-in reports fusion.sketch while sketch editing is active.
        // This tab is also listed for complete toolbar-catalog coverage.
        new("sketchtab", "Sketch", []),
        new("editsnapshottab", "Position", Tools(
            ("Press Pull", "press-pull"), ("Fillet", "fillet"),
            ("Shell", "shell"), ("Move/Copy", "move"),
            ("Measure", "measure"))),
        new("parameshbasefeaturetab", "Direct Mesh Editing", Tools(
            ("Insert Mesh", "insert-mesh"), ("Repair", "mesh-repair"),
            ("Remesh", "mesh-remesh"), ("Reduce", "mesh-reduce"),
            ("Plane Cut", "mesh-plane-cut")))
    ];

    private static Tool[] Tools(params (string Label, string Slug)[] tools) =>
        tools.Select(tool => new Tool(tool.Label, tool.Slug)).ToArray();

    public static ButtonBinding[] ButtonsFor(Tab tab) =>
        Enumerable.Range(0, 5).Select(index => index < tab.Tools.Length
            ? new ButtonBinding
            {
                Key = 13 + index,
                ShortLabel = tab.Tools[index].Label,
                ShortIconPath = "builtin:fusion-tool-" + tab.Tools[index].Slug,
                ShortAction = new ButtonAction
                {
                    Kind = ButtonActionKind.AppCommand,
                    Value = "tool:" + tab.Tools[index].Slug
                }
            }
            : new ButtonBinding { Key = 13 + index }).ToArray();

    public static ButtonBinding[] SolidButtons() => ButtonsFor(Tabs[0]);
}
