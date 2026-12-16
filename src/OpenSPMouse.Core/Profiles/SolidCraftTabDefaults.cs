namespace OpenSPMouse.Core.Profiles;

/// <summary>
/// Editable starter pages for SolidCraft 0.65.0 Design ribbon tabs. Command IDs
/// were checked against the installed command registry and visible ribbon. A
/// command starts a tool or opens its panel; the user still completes the edit.
/// The matching pictograms are original OpenSPMouse artwork.
/// </summary>
internal static class SolidCraftTabDefaults
{
    internal sealed record Tool(string Label, string CommandId,
        ButtonActionKind Kind = ButtonActionKind.AppCommand, string? IconName = null);
    internal sealed record Tab(string Id, string Name, Tool[] Taps, Tool[] Holds);

    internal static readonly Tab[] Tabs =
    [
        new("solidcraft.tab.assemble", "Assemble",
        [
            T("New Component", "component.create"), T("Joint", "joint.create"),
            T("As-Built Joint", "joint.as_built"), T("Rigid Group", "joint.rigid_group"),
            T("Motion Study", "motion.study")
        ],
        [
            T("Joint Origin", "joint.origin"), T("Drive Joints", "joint.drive"),
            T("Motion Link", "joint.motion_link"), T("Motion Trace", "motion.trace"),
            T("Constraint", "assembly.constraint.create")
        ]),
        new("solidcraft.tab.insert", "Insert",
        [
            T("Insert STEP", "file.insert_step"), T("Insert Mesh", "file.insert_mesh"),
            T("Point Cloud", "pointcloud.insert"), T("Canvas", "canvas.insert"),
            T("Fastener", "parts.fastener")
        ],
        [
            T("Insert Gerber", "file.insert_gerber"), T("Insert DXF", "sketch.insert_dxf"),
            T("Insert SVG", "sketch.insert_svg"), T("Decal", "canvas.decal"),
            T("Parts Library", "parts.library")
        ]),
        new("solidcraft.tab.inspect", "Inspect",
        [
            T("Measure", "inspect.measure"), T("Section", "inspect.section"),
            T("Interference", "inspect.interference"), T("Draft Analysis", "inspect.draft"),
            T("Center of Mass", "inspect.center_of_mass")
        ],
        [
            T("Accessibility", "inspect.accessibility"), T("Zebra", "inspect.zebra"),
            T("Curvature Map", "inspect.curvature_map"),
            T("Curvature Comb", "inspect.curvature_comb"), T("Isocurves", "inspect.isocurve")
        ]),
        new("solidcraft.tab.annotate", "Annotate",
        [
            T("Annotation Plane", "annotation.plane.add"),
            T("Control Frame", "annotation.frame.add"),
            T("Datum Feature", "annotation.datum.add"), T("Note", "note.add"),
            T("3D Brush", "sketch.brush_3d")
        ],
        [
            S("Undo", "Ctrl+Z", "generic-undo"),
            S("Redo", "Ctrl+Y", "generic-redo"),
            S("Copy", "Ctrl+C", "generic-copy"),
            S("Paste", "Ctrl+V", "generic-paste"),
            S("Cut", "Ctrl+X", "generic-cut")
        ]),
        new("solidcraft.tab.manage", "Manage",
        [
            T("Parameters", "parameters.change"),
            T("Configurations", "config.table"),
            T("Material", "material.assign"), T("Appearance", "appearance.assign"),
            T("Compute All", "timeline.compute_all")
        ],
        [
            T("Configure", "config.configure"),
            T("Sheet Rules", "sheet.manage_rules"),
            T("Plastic Rules", "plastic.manage_rules"),
            T("Design Units", "document.units"),
            T("Design Properties", "document.metadata")
        ]),
        new("solidcraft.tab.view", "View",
        [
            T("Restore Named View", "view.apply"), T("Save Named View", "view.save"),
            T("Visual Style", "view.visual_style"), T("Perspective", "view.perspective"),
            T("Grid", "view.grid")
        ],
        [
            T("Set Home", "view.set_home"), T("Review", "view.review"),
            T("Ground Shadow", "view.ground_shadow"), T("Scale Bar", "view.scale_bar"),
            T("Navigation Bar", "view.navigation_bar")
        ]),
        new("solidcraft.tab.sheetmetal", "Sheet Metal",
        [
            T("Create Sketch", "sketch.create"), T("Flange", "sheet.flange"),
            T("Path Flange", "sheet.path_flange"), T("Hem", "sheet.hem"),
            T("Fold", "sheet.fold")
        ],
        [
            T("Unfold", "sheet.unfold"), T("Refold", "sheet.refold"),
            T("Flat Pattern", "sheet.flat_pattern"), T("Sheet Rules", "sheet.manage_rules"),
            T("Tab", "sheet.tab")
        ]),
        new("solidcraft.tab.weldments", "Weldments",
        [
            T("Create Sketch", "sketch.create"), T("Frame Member", "frame.member"),
            T("Weld", "weld.create"), T("Mounting Plate", "frame.plate"),
            T("Gusset", "frame.gusset")
        ],
        [
            T("Trim/Extend", "frame.trim"), T("End Cap", "frame.end_cap"),
            T("Endplate", "frame.end_plate"), T("Rotate Member", "frame.rotate_member"),
            T("Parameters", "parameters.change")
        ])
    ];

    internal static ButtonBinding[] ButtonsFor(Tab tab)
    {
        if (tab.Taps.Length != 5 || tab.Holds.Length != 5)
            throw new InvalidOperationException($"SolidCraft tab '{tab.Name}' needs five tap and hold actions.");
        return Enumerable.Range(0, 5).Select(index => new ButtonBinding
        {
            Key = 13 + index,
            ShortLabel = tab.Taps[index].Label,
            ShortAction = Action(tab.Taps[index]),
            ShortIconPath = Icon(tab.Taps[index]),
            LongLabel = tab.Holds[index].Label,
            LongAction = Action(tab.Holds[index]),
            LongIconPath = Icon(tab.Holds[index])
        }).ToArray();
    }

    private static ButtonAction Action(Tool tool) => new()
    {
        Kind = tool.Kind, Value = tool.CommandId
    };

    private static string Icon(Tool tool) => "builtin:" + (tool.IconName ?? (tool.CommandId switch
    {
        "component.create" => "fusion-tool-new-component",
        "joint.create" => "fusion-tool-joint",
        "joint.as_built" => "fusion-tool-as-built-joint",
        "joint.rigid_group" => "fusion-tool-rigid-group",
        "motion.study" => "fusion-tool-motion-study",
        "joint.origin" => "fusion-tool-joint-origin",
        "file.insert_mesh" => "fusion-tool-insert-mesh",
        "inspect.measure" => "fusion-tool-measure",
        "inspect.interference" => "fusion-tool-interference",
        "inspect.draft" => "fusion-tool-draft",
        "material.assign" => "fusion-tool-manage-materials",
        "timeline.compute_all" => "fusion-tool-compute-all",
        "sketch.create" => "mitcad-tool-create-sketch",
        "sheet.flange" => "fusion-tool-sheet-flange",
        "sheet.hem" => "fusion-tool-sheet-hem",
        "sheet.fold" => "fusion-tool-sheet-fold",
        "sheet.unfold" => "fusion-tool-sheet-unfold",
        _ => "solidcraft-tab-" + tool.CommandId.Replace('.', '-').Replace('_', '-')
    }));

    private static Tool T(string label, string commandId) => new(label, commandId);
    private static Tool S(string label, string shortcut, string icon) =>
        new(label, shortcut, ButtonActionKind.Shortcut, icon);
}
