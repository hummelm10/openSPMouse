namespace OpenSPMouse.Core.Profiles;

/// <summary>
/// Starter pages for MitCad's selected ribbon tabs. Command IDs come from the
/// installed MitCad MCP catalogue. Solid inherits the established main page.
/// Icons are original OpenSPMouse artwork shared between compatible tools.
/// </summary>
internal static class MitCadTabDefaults
{
    internal sealed record Tool(string Label, string CommandId, string Icon);
    internal sealed record Tab(string Id, string Name, Tool[] Taps, Tool[] Holds);

    internal static readonly Tab[] Tabs =
    [
        new("mitcad.tab.solid", "Solid", [], []),
        new("mitcad.tab.surface", "Surface",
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
        ]),
        new("mitcad.tab.sheetparts", "Sheet Parts",
        [
            T("Create Sketch", "sketch.create", "mitcad-tool-create-sketch"),
            T("Flange", "sheet.flange", "fusion-tool-sheet-flange"),
            T("Hem", "sheet.hem", "fusion-tool-sheet-hem"),
            T("Bend", "sheet.bend", "mitcad-tab-bend"),
            T("Fold", "sheet.fold", "fusion-tool-sheet-fold")
        ],
        [
            T("Unfold", "sheet.unfold", "fusion-tool-sheet-unfold"),
            T("Convert", "sheet.convert", "fusion-tool-sheet-convert"),
            T("Corner Relief", "sheet.corner_relief", "mitcad-tab-corner-relief"),
            T("Flat Pattern", "sheet.flat_pattern", "mitcad-tab-flat-pattern"),
            T("Cut", "sheet.cut", "mitcad-tab-sheet-cut")
        ]),
        new("mitcad.tab.assembly", "Assembly",
        [
            T("New Component", "solid.new_component", "fusion-tool-new-component"),
            T("Joint", "assemble.joint", "fusion-tool-joint"),
            T("As-Built Joint", "assemble.as_built_joint", "fusion-tool-as-built-joint"),
            T("Rigid Group", "assemble.rigid_group", "fusion-tool-rigid-group"),
            T("Pose", "assemble.pose", "mitcad-tab-assembly-pose")
        ],
        [
            T("Joint Origin", "assemble.joint_origin", "fusion-tool-joint-origin"),
            T("Pocket Insert", "assemble.pocket_insert", "mitcad-tab-pocket-insert"),
            T("Constraint", "assemble.constraint", "mitcad-tab-constraint"),
            T("Contact Set", "assemble.contact_set", "mitcad-tab-contact-set"),
            T("Explode Step", "assemble.explode_step", "mitcad-tab-explode-step")
        ]),
        new("mitcad.tab.build", "Build",
        [
            T("Profile", "build.profile", "mitcad-tab-build-profile"),
            T("Panel", "build.panel", "mitcad-tab-build-panel"),
            T("Linear", "build.linear", "mitcad-tab-build-linear"),
            T("Timber", "build.timber", "mitcad-tab-build-timber"),
            T("Wall", "build.wall", "mitcad-tab-build-wall")
        ],
        [
            T("Floor/Roof", "build.floor_roof", "mitcad-tab-floor-roof"),
            T("Joint", "build.joint", "fusion-tool-joint"),
            T("Weld", "build.weld", "mitcad-tab-weld"),
            T("Gear Drive", "build.gear_drive", "mitcad-tab-gear-drive"),
            T("Casework", "build.casework", "mitcad-tab-casework")
        ]),
        new("mitcad.tab.manage", "Manage",
        [
            T("Recompute All", "manage.recompute_all", "fusion-tool-compute-all"),
            T("Favorite Parameters", "manage.favorite_parameters", "mitcad-tab-favorite-parameters"),
            T("Plastic Rules", "manage.plastic_rules", "mitcad-tab-plastic-rules"),
            T("Materials", "solid.materials", "fusion-tool-manage-materials"),
            T("Appearances", "solid.appearances", "mitcad-tab-appearances")
        ],
        [
            T("Measure", "inspect.measure", "fusion-tool-measure"),
            T("Check Geometry", "inspect.check_geometry", "mitcad-tab-check-geometry"),
            T("Section", "inspect.section", "mitcad-tab-section"),
            T("Draft Analysis", "inspect.draft_analysis", "mitcad-tab-draft-analysis"),
            T("Symmetry Check", "inspect.symmetry_check", "mitcad-tab-symmetry-check")
        ])
    ];

    internal static ButtonBinding[] ButtonsFor(Tab tab)
    {
        if (tab.Taps.Length == 0 && tab.Holds.Length == 0) return [];
        if (tab.Taps.Length != 5 || tab.Holds.Length != 5)
            throw new InvalidOperationException($"MitCad tab '{tab.Name}' needs five tap and hold tools.");

        return Enumerable.Range(0, 5).Select(index => new ButtonBinding
        {
            Key = 13 + index,
            ShortLabel = tab.Taps[index].Label,
            ShortAction = new ButtonAction
            {
                Kind = ButtonActionKind.AppCommand,
                Value = tab.Taps[index].CommandId
            },
            ShortIconPath = "builtin:" + tab.Taps[index].Icon,
            LongLabel = tab.Holds[index].Label,
            LongAction = new ButtonAction
            {
                Kind = ButtonActionKind.AppCommand,
                Value = tab.Holds[index].CommandId
            },
            LongIconPath = "builtin:" + tab.Holds[index].Icon
        }).ToArray();
    }

    private static Tool T(string label, string commandId, string icon) =>
        new(label, commandId, icon);
}
