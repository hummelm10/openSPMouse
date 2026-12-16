# MitCad verification

This log separates command-registry checks from physical SpacePilot Pro checks.
Test only a disposable MitCad design. MitCad's own 3D mouse input must be **off**
when the OpenSPMouse profile is in **MCP Bridge** mode, so one cap movement or
button press has one owner. The runtime banner shows the effective mode and
switch instruction. The named MitCad profile takes precedence over Global.
Native mode yields all motion and buttons to MitCad and stops the MCP bridge;
the displayed OpenSPMouse mappings are informational in that mode.

## Implemented defaults

The Solid page inherits these original icons and editable mappings from the
existing main MitCad page. Editing a main-page key therefore changes Solid too,
unless that key has a Solid-specific override:

| Numbered key | Tap | Hold |
| --- | --- | --- |
| 1 | Create Sketch | Press Pull |
| 2 | Extrude | Draft |
| 3 | Revolve | Loft |
| 4 | Fillet | Chamfer |
| 5 | Hole | Shell |

Surface, Sheet Parts, Assembly, Build, and Manage each have their own five tap
and five hold defaults. Every label, action, and original icon is editable.
The command IDs below are the values sent to MitCad's `ui_command` tool:

| Page | Numbered key | Tap | Hold |
| --- | --- | --- | --- |
| Surface | 1 | Extrude (`surface.extrude`) | Ruled (`surface.ruled`) |
| Surface | 2 | Revolve (`surface.revolve`) | Offset (`surface.offset`) |
| Surface | 3 | Sweep (`surface.sweep`) | Trim (`surface.trim`) |
| Surface | 4 | Loft (`surface.loft`) | Stitch (`surface.stitch`) |
| Surface | 5 | Patch (`surface.patch`) | Unstitch (`surface.unstitch`) |
| Sheet Parts | 1 | Create Sketch (`sketch.create`) | Unfold (`sheet.unfold`) |
| Sheet Parts | 2 | Flange (`sheet.flange`) | Convert (`sheet.convert`) |
| Sheet Parts | 3 | Hem (`sheet.hem`) | Corner Relief (`sheet.corner_relief`) |
| Sheet Parts | 4 | Bend (`sheet.bend`) | Flat Pattern (`sheet.flat_pattern`) |
| Sheet Parts | 5 | Fold (`sheet.fold`) | Cut (`sheet.cut`) |
| Assembly | 1 | New Component (`solid.new_component`) | Joint Origin (`assemble.joint_origin`) |
| Assembly | 2 | Joint (`assemble.joint`) | Pocket Insert (`assemble.pocket_insert`) |
| Assembly | 3 | As-Built Joint (`assemble.as_built_joint`) | Constraint (`assemble.constraint`) |
| Assembly | 4 | Rigid Group (`assemble.rigid_group`) | Contact Set (`assemble.contact_set`) |
| Assembly | 5 | Pose (`assemble.pose`) | Explode Step (`assemble.explode_step`) |
| Build | 1 | Profile (`build.profile`) | Floor/Roof (`build.floor_roof`) |
| Build | 2 | Panel (`build.panel`) | Joint (`build.joint`) |
| Build | 3 | Linear (`build.linear`) | Weld (`build.weld`) |
| Build | 4 | Timber (`build.timber`) | Gear Drive (`build.gear_drive`) |
| Build | 5 | Wall (`build.wall`) | Casework (`build.casework`) |
| Manage | 1 | Recompute All (`manage.recompute_all`) | Measure (`inspect.measure`) |
| Manage | 2 | Favorite Parameters (`manage.favorite_parameters`) | Check Geometry (`inspect.check_geometry`) |
| Manage | 3 | Plastic Rules (`manage.plastic_rules`) | Section (`inspect.section`) |
| Manage | 4 | Materials (`solid.materials`) | Draft Analysis (`inspect.draft_analysis`) |
| Manage | 5 | Appearances (`solid.appearances`) | Symmetry Check (`inspect.symmetry_check`) |

When MitCad reports an active sketch, including a Sketch command panel, the LCD
switches to these defaults regardless of the selected ribbon tab:

| Numbered key | Tap | Hold |
| --- | --- | --- |
| 1 | Line | 3-Point Arc |
| 2 | Rectangle | Slot |
| 3 | Circle | Trim |
| 4 | Dimension | Offset |
| 5 | Project | Mirror |

The bridge reads the six selected ribbon tabs through Windows UI Automation:
MitCad's ribbon `QTabBar` exposes `TabItem` names and
`SelectionItemPattern.IsSelected`. It does not click or activate a tab. MitCad's
MCP `ui_state` supplies the separate Sketch signal. This tab detection was
observed with MitCad 0.89.0 on Windows 11; a MitCad update that changes its Qt
accessibility tree or tab names needs another compatibility check. During a
transient unreadable tab the bridge retains the last page; an unrelated
selected tab returns to the main MitCad page. Schema 12 adds missing tab pages;
schema 13 restores Manage in early saved schema 12 profiles. Existing contexts
are not replaced. On upgrade, keys customized or removed
from the old main page continue to inherit that mapping instead of receiving a
new stock tab override.

The base FIT/TOP keys still use the Global view defaults. HID 9 and 10 roll the
camera 90° clockwise and counterclockwise. MitCad's command registry has no
roll command; the bridge reads the current camera with `ui_camera` and changes
only its `up` vector, retaining eye and target.

## Checks completed

- Earlier physical test: with MitCad's native input off, MCP Bridge motion
  followed pan, zoom, and all three rotations smoothly. FIT and TOP acted once.
- MitCad 0.89.0 live MCP: in an unsaved disposable design containing one box,
  all ten main-page commands started or opened their expected selection prompt.
  Each was canceled. Sweep was rejected in that simple design, so the second
  hold uses Draft, which started successfully.
- In a disposable sketch, `ui_state.sketch` stayed non-null while editing and
  while Project, Offset, and Mirror panels were open. All ten Sketch commands
  started and were canceled. The temporary sketch was undone.
- The running OpenSPMouse app followed the foreground MitCad process, selected
  its MCP Bridge profile, showed the mode banner, and changed its preview from
  **MitCad** to **MitCad · Sketch** and back when the disposable sketch opened
  and closed. HID input and LCD both reported Connected.
- A direct MCP camera probe rolled the disposable view and restored its exact
  previous pose. Automated tests cover the 90° math, MCP handshake, command
  rejection, EOF reconnect, and profile migration without replacing edited
  actions, icons, or the user's MCP mode.
- Physical main-page check: numbered key 1 tapped for Create Sketch and held
  for Press Pull. Each started once, matched its large/small LCD icon, and
  MitCad remained responsive with native device input off.
- Physical main-page taps 2–5 started Extrude, Revolve, Fillet, and Hole once
  each, matched their large LCD icons, and left MitCad responsive.
- Physical main-page holds 2–5 started Draft, Loft, Chamfer, and Shell once
  each, matched their smaller LCD icons, and left MitCad responsive.
- Physical Sketch entry changed the LCD to **MitCad · Sketch** with five tap
  and five hold icons. Numbered key 1 tapped for Line and held for 3-Point Arc;
  both started once with matching icons and MitCad responsive.
- Physical Sketch keys 2–5 tapped for Rectangle, Circle, Dimension, and Project
  and held for Slot, Trim, Offset, and Mirror. All eight actions ran once with
  matching large/small icons; the LCD stayed on Sketch during command panels
  and returned to MitCad when the sketch finished.
- Physical 90° base keys rolled clockwise and counterclockwise by one quarter
  turn each, smoothly and with the box centered; MitCad remained responsive.
- Physical FRONT/RIGHT taps and their BACK/LEFT holds, plus TOP's BOTTOM hold,
  reached the named view once each with smooth fitted transitions and MitCad
  responsive.
- Physical FIT and Isometric each ran once with a smooth fitted transition and
  MitCad responsive. Together with TOP and the two 90° keys, the dedicated
  view-button set has passed on the disposable box.
- Pressing TOP and then moving the cap during its transition stopped the glide
  cleanly; physical pan, zoom, and rotations then followed smoothly once for
  20 seconds with MitCad responsive.
- Stopping only the `mitcad-cli.exe` child owned by OpenSPMouse caused the bridge
  to create a replacement CLI while MitCad stayed open. Physical cap motion and
  FIT then recovered smoothly once with MitCad responsive.
- After physical USB unplug/replug, Input and LCD both returned to Connected,
  the MitCad function page redrew fully without a key press, and cap navigation
  resumed smoothly once.
- Physical Pan/Zoom and Rotation mode buttons each disabled only their named
  motion group, changed the LCD indicator, and restored the mode on the second
  press. MitCad remained responsive.
- Physical Dominant mode constrained mixed cap motion to the leading axis and
  its indicator followed both presses; the previous OFF state was restored.
  Sensitivity +/− changed motion speed as expected with no duplicate movement.
- In temporary Native mode with MitCad's own 3D mouse input on, the cap and FIT
  worked once. TOP did not act because its native assignment is absent in the
  current MitCad preferences. OpenSPMouse did not run an MCP CLI while MitCad
  was foreground, confirming Native mode yielded device ownership. MitCad's
  own input was turned off again, MCP Bridge restored and saved, then cap,
  FIT, and TOP each worked once with the MitCad LCD page.
- After restarting OpenSPMouse from the saved schema 11 profile, MCP Bridge
  remained selected. Input and LCD were Connected, and the physical MitCad
  page, saved brightness, cap motion, and a numbered tool key all worked once.
- Foreground switching from MitCad to an ordinary app and back changed the
  physical LCD between MitCad and Global promptly; returning to MitCad restored
  cap motion and FIT once without a duplicate input source.
- In the tab-aware desktop build, physical LCD pages for Surface, Sheet Parts,
  Assembly, Build, and Manage followed the selected MitCad ribbon tabs and showed
  all five tap and five hold labels with their icons. Manage initially fell back
  to the main page because an interim saved schema 12 profile lacked that context;
  schema 13 restored the missing page without replacing the other mappings, and
  the physical Manage page then passed. During the Assembly check the configured
  idle Picture Viewer briefly appeared. The controller now treats application
  and tab changes as activity, returning only automatically opened idle applets
  to the function page; a manually selected applet stays open.
- Entering Sketch from Surface showed the Sketch page, then finishing Sketch
  restored Surface with smooth cap motion. On Surface, numbered key 1 tapped
  for Surface Extrude and held for Ruled; both started once with matching LCD
  icons, and MitCad stayed responsive. The migrated schema 13 profile was saved
  with MCP Bridge, all tab pages, and 100% LCD image brightness intact.
- Read-only Windows UI Automation inspection of MitCad 0.89.0 identified one
  selected ribbon `TabItem` among Solid, Surface, Sheet Parts, Assembly, Build,
  and Manage. This proved the local selected-tab signal without changing the
  user's current MitCad page.
- The live MitCad 0.89.0 MCP registry listed all 50 proposed non-Solid,
  non-Sketch tab commands with `agents: true`. In a separate disposable design,
  all ten Surface commands opened and canceled without a commit; Extrude,
  Revolve, and Sweep needed a sketch containing a line and circle. Nine Sheet
  Parts feature commands opened and canceled without a commit after creating
  sheet rules and a 1 mm sheet body; Create Sketch opened its plane picker and
  was canceled with MCP `ui_type Escape`.
- With a second disposable component, all ten Assembly commands opened and
  canceled without a commit. All ten Build commands did the same with a box.
  All ten Manage commands were accepted: Recompute All ran immediately, and
  the other actions and panels were canceled. The probe design was saved under
  ignored `local-data/mitcad-test-designs/`; the user's original unsaved design
  remained open and unchanged.
- A one-minute physical mixed-use check switched among all six named tabs,
  exercised pan, zoom, rotation, two numbered tool keys, FIT, and TOP. The LCD
  followed each tab, every tested action happened once, and MitCad remained
  responsive throughout.

## Windows 11 completion result

The current MitCad 0.89.0 and SpacePilot Pro passed the personal Windows 11
navigation, physical page, Sketch handoff, and sustained responsiveness checks.
All 50 new tab commands were accepted through live MCP in disposable geometry;
the Surface key 1 tap/hold pair passed through the physical button path. The
main and Sketch pages' twenty tap/hold actions passed physically in earlier
checks. The deterministic profile resolver and bridge tests cover page routing
and fallback. This completes MitCad for the current personal build.

Windows 10 device testing remains a separate release gate because no Windows 10
computer is currently available. A future MitCad version needs another tab
accessibility check. [MitCad MCP documentation](https://github.com/mitcad/Mitcad/blob/main/docs/mcp.md)
describes `ui_navigate`, `ui_command`, `ui_state`, and `ui_camera`.

## View animation finding

The previous build's physical base views jumped when OpenSPMouse invoked MitCad's
MCP `view.*` commands. MitCad's Smooth view transitions preference was already on.
In MitCad 0.89.0, the [MCP handler](https://github.com/mitcad/Mitcad/blob/v0.89.0/app/MainWindowMcpUi.cpp)
settles `view.*` animations before replying. The new bridge computes a target
camera with read-only `model_render`, using selected bounds for Fit, then streams
original interpolated `ui_camera` poses for standard views, Fit, and 90° roll.
It ends the stream before cap motion takes over. Optional MCP tools and projection
modes that cannot stream safely fall back to the established command. Fake MCP
tests cover endpoints, Fit selection, older-tool fallback, and cap handoff.
The current build's physical TOP key glided smoothly to a fitted view and left
MitCad responsive. MitCad's session log recorded 14 poses drawn across 29
frames for that transition. Read-only `model_render` queries returned centered,
fitted target cameras in the expected directions for Front, Back, Left, Right,
Top, Bottom, and Isometric. Both physical 90° roll keys then passed with smooth
quarter-turns and preserved centering. FRONT/RIGHT taps, BACK/LEFT/BOTTOM holds,
FIT, and Isometric all passed with smooth fitted transitions as well.
