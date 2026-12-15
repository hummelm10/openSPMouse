namespace OpenSPMouse.Core.Profiles;

/// <summary>
/// Starter tool pages for Fusion tabs observed through its public toolbar API,
/// including the separate 3D PCB workspace. IDs are lowercase toolbar IDs
/// sent by the add-in.
/// A tool slug is resolved to a fixed native command ID by the private add-in.
/// </summary>
internal static class FusionTabDefaults
{
    internal sealed record Tool(string Label, string Slug);
    internal sealed record HeldAction(string Label, ButtonActionKind Kind, string Value, string Icon);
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
        // PCB3DEnvironment is a separate Fusion workspace. Its visible PCB3DTab
        // must not reuse the hidden Design workspace's PCBTab mappings.
        new("pcb3dtab", "3D PCB", Tools(
            ("Edit Board Outline", "pcb3d-edit-outline"),
            ("Define Board", "pcb3d-define-board"),
            ("Create PCB Sketch", "pcb3d-create-sketch"),
            ("PCB Hole", "pcb3d-hole"),
            ("Move Component", "pcb3d-move-component"))),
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

    public static ButtonBinding[] ButtonsFor(Tab tab) => CreateButtonsFor(tab, includeHolds: true);

    // Schema 6 used these exact bindings. Keep the old shape for safe migration
    // of saved profiles that may contain customized or deliberately empty keys.
    internal static ButtonBinding[] SchemaSixButtonsFor(Tab tab) =>
        CreateButtonsFor(tab, includeHolds: false);

    internal static ButtonBinding SchemaSevenDirectMeshFirstButton()
    {
        var tab = Tabs.Single(item => item.ToolbarId == "parameshbasefeaturetab");
        var binding = SchemaSixButtonsFor(tab)[0];
        SetHold(binding, ToolHold("Tessellate", "mesh-tessellate"));
        return binding;
    }

    private static ButtonBinding[] CreateButtonsFor(Tab tab, bool includeHolds)
    {
        var held = includeHolds ? HoldsFor(tab.ToolbarId) : [];
        return Enumerable.Range(0, 5).Select(index =>
        {
            var binding = index < tab.Tools.Length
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
                : new ButtonBinding { Key = 13 + index };
            if (includeHolds) SetHold(binding, held[index]);
            return binding;
        }).ToArray();
    }

    internal static void SetHold(ButtonBinding binding, HeldAction hold)
    {
        binding.LongLabel = hold.Label;
        binding.LongIconPath = hold.Icon;
        binding.LongAction = new ButtonAction { Kind = hold.Kind, Value = hold.Value };
    }

    internal static HeldAction[] SketchHolds() => ToolsAsHolds(
        ("3-Point Arc", "sketch-arc"), ("Center-to-Center Slot", "sketch-slot"),
        ("Trim", "sketch-trim"), ("Offset", "sketch-offset"),
        ("Mirror", "sketch-mirror"));

    internal static HeldAction[] GenericShortcutHolds() =>
    [
        ShortcutHold("Undo", "Ctrl+Z", "generic-undo"),
        ShortcutHold("Redo", "Ctrl+Y", "generic-redo"),
        ShortcutHold("Copy", "Ctrl+C", "generic-copy"),
        ShortcutHold("Paste", "Ctrl+V", "generic-paste"),
        ShortcutHold("Cut", "Ctrl+X", "generic-cut")
    ];

    private static HeldAction[] HoldsFor(string toolbarId) => toolbarId switch
    {
        "solidtab" or "basefeaturesolidtab" => ToolsAsHolds(
            ("Press Pull", "press-pull"), ("Sweep", "sweep"),
            ("Loft", "loft"), ("Chamfer", "chamfer"), ("Shell", "shell")),
        "surfacetab" or "basefeaturesurfacetab" => ToolsAsHolds(
            ("Ruled", "surface-ruled"), ("Offset", "surface-offset"),
            ("Trim", "surface-trim"), ("Stitch", "surface-stitch"),
            ("Unstitch", "surface-unstitch")),
        "parameshoutertab" => ToolsAsHolds(
            ("Tessellate", "mesh-tessellate"), ("Generate Face Groups", "mesh-face-groups"),
            ("Direct Edit", "mesh-direct-edit"), ("Smooth", "mesh-smooth"),
            ("Combine", "mesh-combine")),
        "parameshbasefeaturetab" => ToolsAsHolds(
            ("Measure", "measure"), ("Generate Face Groups", "mesh-face-groups"),
            ("Direct Edit", "mesh-direct-edit"), ("Smooth", "mesh-smooth"),
            ("Combine", "mesh-combine")),
        "formtab" => ToolsAsHolds(
            ("Sphere", "form-sphere"), ("Torus", "form-torus"),
            ("Quadball", "form-quadball"), ("Pipe", "form-pipe"),
            ("Face", "form-face")),
        "sheetmetaltab" => ToolsAsHolds(
            ("Unfold", "sheet-unfold"), ("Convert to Sheet Metal", "sheet-convert"),
            ("Extrude", "extrude"), ("Hole", "hole"), ("Thread", "thread")),
        "plastictab" => ToolsAsHolds(
            ("Create Sketch", "create-sketch"), ("Extrude", "extrude"),
            ("Revolve", "revolve"), ("Hole", "hole"),
            ("Press Pull", "press-pull")),
        "assemblytab" => ToolsAsHolds(
            ("New Component", "new-component"), ("Joint Origin", "joint-origin"),
            ("Move", "move"), ("Align", "align"), ("Measure", "measure")),
        "managetab" => GenericShortcutHolds(),
        "toolstab" =>
        [
            ToolHold("Modeling Tools", "modeling-tools"),
            ToolHold("Nest Preparation", "nest-preparation"),
            ShortcutHold("Save", "Ctrl+S", "generic-save"),
            ShortcutHold("Undo", "Ctrl+Z", "generic-undo"),
            ShortcutHold("Redo", "Ctrl+Y", "generic-redo")
        ],
        "pcbtab" => ToolsAsHolds(
            ("Copy EAGLE Profile", "pcb-copy-eagle-profile"),
            ("Flip Component", "pcb-flip-component"),
            ("UCS", "ucs"), ("Offset Plane", "offset-plane"),
            ("Measure", "measure")),
        "pcb3dtab" => ToolsAsHolds(
            ("Flip Component", "pcb3d-flip-component"),
            ("Link to 2D PCB", "pcb3d-link-2d"),
            ("3D PCB Settings", "pcb3d-settings"),
            ("Measure", "measure"), ("Interference", "interference")),
        "package3dtab" => ToolsAsHolds(
            ("Axial Generator", "package-axial"), ("BGA Generator", "package-bga"),
            ("Chip Generator", "package-chip"), ("SOIC Generator", "package-soic"),
            ("QFN Generator", "package-qfn")),
        "sketchtab" => SketchHolds(),
        "editsnapshottab" => ToolsAsHolds(
            ("Edit Face", "edit-face"), ("Chamfer", "chamfer"),
            ("Draft", "draft"), ("Scale", "scale"),
            ("Combine", "combine")),
        _ => throw new InvalidOperationException($"No Fusion hold defaults for {toolbarId}.")
    };

    private static HeldAction[] ToolsAsHolds(params (string Label, string Slug)[] tools) =>
        tools.Select(tool => ToolHold(tool.Label, tool.Slug)).ToArray();

    private static HeldAction ToolHold(string label, string slug) =>
        new(label, ButtonActionKind.AppCommand, "tool:" + slug, "builtin:fusion-tool-" + slug);

    private static HeldAction ShortcutHold(string label, string chord, string icon) =>
        new(label, ButtonActionKind.Shortcut, chord, "builtin:" + icon);

    public static ButtonBinding[] SolidButtons() => ButtonsFor(Tabs[0]);

    internal static ButtonBinding[] SchemaSixSolidButtons() => SchemaSixButtonsFor(Tabs[0]);
}
