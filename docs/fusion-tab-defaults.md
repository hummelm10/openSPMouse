# Fusion Design starter pages

The private Fusion add-in reports the active Design toolbar tab as
`fusion.tab.<lowercase toolbar ID>`. While a sketch is being edited, it reports
`fusion.sketch` first. OpenSPMouse stores those contexts in the Autodesk Fusion
profile. The following defaults came from a local capture of Fusion's public
toolbar API on 2026-12-15. Tabs hidden in that capture are listed because Fusion
exposes them when their corresponding editor or document state is active.

| Fusion tab ID | LCD page | F1 | F2 | F3 | F4 | F5 |
| --- | --- | --- | --- | --- | --- | --- |
| `SolidTab` | Solid | Create Sketch | Extrude | Revolve | Fillet | Hole |
| `SurfaceTab` | Surface | Extrude | Revolve | Sweep | Loft | Patch |
| `ParaMeshOuterTab` | Mesh | Insert Mesh | Repair | Remesh | Reduce | Plane Cut |
| `FormTab` | Form | Box | Plane | Cylinder | Edit Form | Insert Edge |
| `SheetMetalTab` | Sheet Metal | Create Sketch | Flange | Hem | Lofted Flange | Fold |
| `PlasticTab` | Plastic | Rib | Web | Shell | Draft | Fillet |
| `AssemblyTab` | Assembly | Insert Component | Joint | As-Built Joint | Rigid Group | Motion Study |
| `ManageTab` | Manage | Bill of Materials | — | — | — | — |
| `ToolsTab` | Utilities | 3D Print | Manage Materials | Compute All | Measure | Interference |
| `PCBTab` | PCB | Create PCB | PCB Profile | Edit EAGLE Profile | Move Components | PCB Status |
| `PCB3DTab` (`PCB3DEnvironment`) | 3D PCB | Edit Board Outline | Define Board | Create PCB Sketch | PCB Hole | Move Component |
| `Package3DTab` | Package | Move/Copy | Measure | Package Generator | — | — |
| `BasefeatureSolidTab` | Base Feature Solid | Create Sketch | Extrude | Revolve | Fillet | Hole |
| `BasefeatureSurfaceTab` | Base Feature Surface | Extrude | Revolve | Sweep | Loft | Patch |
| `SketchTab` | Sketch | Line | Rectangle | Circle | Dimension | Project |
| `EditSnapshotTab` | Position | Press Pull | Fillet | Shell | Move/Copy | Measure |
| `ParaMeshBaseFeatureTab` | Direct Mesh Editing | Insert Mesh | Repair | Remesh | Reduce | Plane Cut |

The smaller LCD icons show these **hold** defaults for the same five keys:

| Fusion tab | F1 hold | F2 hold | F3 hold | F4 hold | F5 hold |
| --- | --- | --- | --- | --- | --- |
| Solid / Base Feature Solid | Press Pull | Sweep | Loft | Chamfer | Shell |
| Surface / Base Feature Surface | Ruled | Offset | Trim | Stitch | Unstitch |
| Mesh | Tessellate | Generate Face Groups | Direct Edit | Smooth | Combine |
| Direct Mesh Editing | Measure | Generate Face Groups | Direct Edit | Smooth | Combine |
| Form | Sphere | Torus | Quadball | Pipe | Face |
| Sheet Metal | Unfold | Convert to Sheet Metal | Extrude | Hole | Thread |
| Plastic | Create Sketch | Extrude | Revolve | Hole | Press Pull |
| Assembly | New Component | Joint Origin | Move/Copy | Align | Measure |
| Manage | Undo | Redo | Copy | Paste | Cut |
| Utilities | Modeling Tools | Nest Preparation | Save | Undo | Redo |
| PCB | Copy EAGLE Profile | Flip Component | UCS | Offset Plane | Measure |
| 3D PCB | Flip Component | Link to 2D PCB | 3D PCB Settings | Measure | Interference |
| Package | Axial Generator | BGA Generator | Chip Generator | SOIC Generator | QFN Generator |
| Sketch | 3-Point Arc | Center-to-Center Slot | Trim | Offset | Mirror |
| Position | Edit Face | Chamfer | Draft | Scale | Combine |

The five numbered function keys use **tap** for the first table and **hold**
for the second. Every action and icon remains editable. The base view keys keep their
camera actions, including HID 9 and 10 for clockwise and counterclockwise 90°
rolls; no numbered function-key default changes the view. The fallback
`fusion.design` page uses the Solid tools, and `fusion.tab.solidtab` inherits
that page so editing the fallback changes the normal Solid page. The
`fusion.tab.sketchtab` page mirrors the existing sketch shortcuts for brief
transitions before Fusion reports `fusion.sketch`.

Each tool action stores a symbolic `tool:<slug>` value. The add-in resolves only
allowlisted slugs to native Fusion command IDs. The core neither stores raw
command IDs in user profiles nor runs arbitrary native commands. The editable
icon names are listed in `src/OpenSPMouse.App/Assets/ButtonIcons/fusion-tools.tsv`;
their original generated PNGs use `builtin:fusion-tool-<slug>`.

Profile schema 5 replaces exact, unedited schema 4 view defaults on F1–F5 with
the Solid tool defaults and adds the 16 missing tab pages. Schema 6 adds Global
mouse actions for the five numbered keys and maps the two physical 90-degree
base keys: HID 9 clockwise and HID 10 counterclockwise. Fusion's app/context
pages override the stock Global mouse actions. Custom app/global bindings,
custom context keys, and deliberately removed keys remain as saved. Upgrades
happen in memory until the profile is saved. Schema 6 loads do not reseed keys
removed to use an inherited mapping. Schema 7 adds the held actions and icons
only to exact, unedited schema 6 stock bindings. Schema 8 corrects the Direct
Mesh Editing F1 hold from Tessellate to Measure for exact schema 7 stock
bindings. Schema 9 adds the separately observed 3D PCB workspace page to
existing Fusion profiles without changing the older Design PCB page or edited
keys. Schema 10 adds independent LCD applet preferences. These migrations
preserve customized and removed keys.

The sketch shortcuts have been exercised in Fusion. The new Solid tools and
other tab pages, especially commands in hidden Assembly and PCB contexts,
require live checks before they count as verified integrations.
