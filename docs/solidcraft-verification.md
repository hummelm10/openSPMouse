# SolidCraft setup and verification

This guide covers the SolidCraft 0.65.0 starter integration. The command IDs below were checked against the installed `solidcraft-cli 0.65.0` command registry and the visible ribbon. On Windows 11, live device checks have confirmed smooth six-axis motion, Model and Sketch tap/hold actions, Surface keys 1–2 in the revised layout, context return, fitted dedicated views, cap handoff, and both 90° roll keys. All additional Design pages followed the ribbon on the physical LCD; Assemble, Insert, and Inspect actions passed. Other tab actions and recovery checks remain open. They are deferred during Onshape development and must be revisited before final release; no untested button is recorded as passed.

## Connect both local channels

SolidCraft uses two independent connections. Its master 3D mouse navigation switch must also be on:

| Connection | SolidCraft setting | What OpenSPMouse uses it for |
| --- | --- | --- |
| [3D mouse device-app bridge](https://github.com/tangency-labs/solidcraft/blob/v0.65.0/docs/3d-mouse.md#device-apps-the-navigation-bridge) on `127.0.0.1:8765` | **Preferences → Input → 3D mouse → Navigate with the 3D mouse** and **Navigate with a device app on this computer** | The first is the master navigation switch; the second selects the OpenSPMouse bridge for six-axis cap motion and unassigned device buttons. SolidCraft connects to OpenSPMouse. |
| [Authenticated desktop control channel](https://github.com/tangency-labs/solidcraft/blob/v0.65.0/docs/control-protocol.md#token), normally on `127.0.0.1:27878` | **Preferences → Assistant → Agents through MCP → Let AI agents connect** | Active ribbon and Sketch pages; numbered tool actions; smooth fitted view changes and 90° rolls. OpenSPMouse connects to SolidCraft. |

Enable all three switches in SolidCraft, click **Apply** or **OK** in Preferences, then focus a design. Without Apply or OK, a switch can appear changed for that dialog and then revert. The device-app and control switches default to off on a new SolidCraft install. The control setting is saved by SolidCraft for later launches; its port can vary when 27878 is occupied. OpenSPMouse discovers the current port and per-launch token from SolidCraft's user-local control files. No separate MCP client is needed. See SolidCraft's [3D mouse preferences](https://github.com/tangency-labs/solidcraft/blob/v0.65.0/crates/ui-egui/src/prefs/fields/mouse3d.rs), [control-channel discovery notes](https://github.com/tangency-labs/solidcraft/blob/v0.65.0/docs/control-protocol.md#finding-the-port), and [MCP setting description](https://github.com/tangency-labs/solidcraft/blob/v0.65.0/docs/mcp.md#the-app-listens-when-turned-on).

When both channels are available, OpenSPMouse reports **SolidCraft motion and tool channels connected**. That status does not establish that the master navigation switch is on; when it is off, SolidCraft can accept the bridge connection yet ignore cap motion. If only the device-app bridge is available, cap navigation can still work with the master switch on, but the SolidCraft tool mappings and automatic tool page selection cannot. If motion is missing, check both 3D mouse switches and port 8765.

The device-app bridge accepts cap, button, and standard-view messages. SolidCraft's separate [`ui.start`](https://github.com/tangency-labs/solidcraft/blob/v0.65.0/docs/control-protocol.md#ui) method launches a tool as a toolbar click would; it does not complete a feature until you confirm the tool in SolidCraft. OpenSPMouse reads `ui.inspect.ui.tab` to follow Model, Surface, Assemble, Insert, Inspect, Annotate, Manage, View, Sheet Metal, and Weldments. `SKETCH` takes precedence while editing. Unrecognized tabs use the profile's main-page Model mappings. Commands that open a native file chooser or perform an immediate operation may have no persistent tool/dialog in `ui.start` feedback; OpenSPMouse reports them as unconfirmed rather than suggesting an unsafe retry.

## Starter function keys

The five numbered keys have editable tap and hold commands. Each has an original OpenSPMouse icon on the LCD; a held action is shown with a smaller icon and label. The Model page is the SolidCraft profile's main page. The other Design tabs and Sketch override it in their contexts. Customized mappings and images survive profile upgrades. The editor's dropdown names include the application and page, so Model Extrude and Surface Extrude remain distinguishable while their LCD labels stay short.

| Key | Model tap | Model hold | Surface tap | Surface hold | Sketch tap | Sketch hold |
| --- | --- | --- | --- | --- | --- | --- |
| 1 | Create Sketch | Press Pull | Create Sketch | Patch | Line | 3-Point Arc |
| 2 | Extrude | Sweep | Extrude | Ruled | Rectangle | Slot |
| 3 | Revolve | Loft | Revolve | Offset | Circle | Trim |
| 4 | Fillet | Chamfer | Sweep | Trim | Dimension | Offset |
| 5 | Hole | Shell | Loft | Stitch | Project | Mirror |

The underlying IDs are SolidCraft's own [documented command registry](https://github.com/tangency-labs/solidcraft/blob/v0.65.0/docs/features.md). For example, Model key 2 starts `solid.extrude`, Surface key 2 starts `surface.extrude`, and Sketch key 2 starts `sketch.rectangle.two_point`. The OpenSPMouse editor shows named choices and the command value. These defaults can be changed without modifying SolidCraft itself.

| Design tab | Numbered-key taps, 1–5 | Numbered-key holds, 1–5 |
| --- | --- | --- |
| Assemble | New Component, Joint, As-Built Joint, Rigid Group, Motion Study | Joint Origin, Drive Joints, Motion Link, Motion Trace, Constraint |
| Insert | Insert STEP, Insert Mesh, Point Cloud, Canvas, Fastener | Insert Gerber, Insert DXF, Insert SVG, Decal, Parts Library |
| Inspect | Measure, Section, Interference, Draft Analysis, Center of Mass | Accessibility, Zebra, Curvature Map, Curvature Comb, Isocurves |
| Annotate | Annotation Plane, Control Frame, Datum Feature, Note, 3D Brush | Undo, Redo, Copy, Paste, Cut |
| Manage | Parameters, Configurations, Material, Appearance, Compute All | Configure, Sheet Rules, Plastic Rules, Design Units, Design Properties |
| View | Restore Named View, Save Named View, Visual Style, Perspective, Grid | Set Home, Review, Ground Shadow, Scale Bar, Navigation Bar |
| Sheet Metal | Create Sketch, Flange, Path Flange, Hem, Fold | Unfold, Refold, Flat Pattern, Sheet Rules, Tab |
| Weldments | Create Sketch, Frame Member, Weld, Mounting Plate, Gusset | Trim/Extend, End Cap, Endplate, Rotate Member, Parameters |

Insert commands can open a native file chooser. View commands can change display settings. Some Inspect and Annotate commands need selected geometry or an active editing mode, so a selection prompt or a disabled command in the wrong state is expected. Design Annotate exposes only five useful launchable actions in the current ribbon, so its five holds use familiar Undo/Redo/Copy/Paste/Cut shortcuts. These pages were seeded from the v0.65.0 registry and ribbon; physical key-by-key validation remains open. Drawing workspace commands were not added because its Annotate commands are disabled in this build. The visible **Design Annotate** tab is supported.

The reproducible [command audit](../tools/Audit-SolidCraftCommands.ps1) checks the default `ui.start` IDs against `solidcraft-cli commands`. Against the installed 0.65.0 build on 2026-12-15 it found **100 unique stock command IDs: 90 enabled, 10 context-dependent Sketch commands, 0 missing or otherwise disabled**. The Sketch commands report “no sketch is being edited” in the CLI's blank context; the live Sketch page checks above passed while editing a sketch. Eight Insert commands are marked as potentially opening a native file chooser. A local CSV report is written to ignored `local-data/solidcraft-command-audit.csv`. In the disposable design, direct `ui.start` separately opened and canceled matching dialogs for `joint.create`, `sheet.flange`, `frame.member`, and `annotation.plane.add`; `view.grid` toggled and restored its setting. The remaining new-tab commands are registry and ribbon verified, pending physical key checks.

The dedicated FIT, Top/Bottom, Front/Back, Right/Left, and Isometric base view keys remain available. OpenSPMouse uses SolidCraft's [`view.navigate`](https://github.com/tangency-labs/solidcraft/blob/v0.65.0/docs/control-protocol.md#example) command to request a fitted animated transition for those views when the control channel is available. The two separate Rotate 90° keys request clockwise and counterclockwise quarter-turns through the same command. If the control channel is unavailable, standard views can fall back to the device-app bridge; tool starts, fitted control views, and 90° roll cannot.

## Physical completion checks

Use a disposable SolidCraft design with a simple solid body and a sketch. Save any unrelated work first. Cancel each opened tool before testing the next. Record each check as passed only after observing the physical viewport and SpacePilot LCD; control-protocol and command-registry checks alone do not establish device behavior.

1. **Connections and ownership — passed on Windows 11:** Both local channels connected; cap pan, zoom and all rotations followed smoothly once in the disposable design.
2. **Model page — passed on Windows 11:** Five taps and holds matched the LCD, started once, and left SolidCraft responsive.
3. **Surface page — revised keys 1–2 passed on Windows 11:** Create Sketch/Patch and Surface Extrude/Ruled each started once and matched their large and small icons. The earlier layout's remaining tools passed before their positions shifted; confirm revised keys 3–5 during the final mixed check.
4. **Sketch page — passed on Windows 11:** Five taps and holds matched; Sketch overrode Surface, returned to Surface on finish, and cap motion remained smooth.
5. **Views and roll — passed on Windows 11:** Dedicated fitted views animated smoothly, cap motion took over cleanly, and physical roll keys 9/10 made clockwise/counterclockwise quarter-turns.
6. **Additional Design tabs — in progress on Windows 11:** All eight pages followed their ribbon tabs on the physical LCD with five tap and five hold labels/icons. Assemble, Insert, and Inspect each passed all ten physical actions once in the disposable design, canceling tools and file choosers between actions. Annotate, Manage, View, Sheet Metal, and Weldments key actions remain to check. Record any command disabled by selection or document state.
7. **Modes and profile routing — pending:** Toggle Dominant, Pan/Zoom, and Rotation one at a time and verify their LCD indicators and actual motion. Restore the preferred settings. Switch to another desktop app and back; confirm Global and SolidCraft pages follow focus, with one action per key press.
8. **Recovery and sustained use — pending:** Unplug and reconnect the device; Input and LCD should reconnect and redraw without another key press. Restart SolidCraft normally and confirm the three settings remain enabled and both channels reconnect. Restart OpenSPMouse, then use cap motion, views, and numbered tools intermittently for at least one minute without duplicate actions or loss of responsiveness.

After these checks, record the SolidCraft version, Windows version, results, and any rejected command or page mismatch here. Windows 10 hardware verification remains a separate pending release check because no Windows 10 test machine is currently available.
