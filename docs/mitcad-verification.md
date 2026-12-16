# MitCad verification

This log separates command-registry checks from physical SpacePilot Pro checks.
Test only a disposable MitCad design. MitCad's own 3D mouse input must be **off**
when the OpenSPMouse profile is in **MCP Bridge** mode, so one cap movement or
button press has one owner. The runtime banner shows the effective mode and
switch instruction. The named MitCad profile takes precedence over Global.
Native mode yields all motion and buttons to MitCad and stops the MCP bridge;
the displayed OpenSPMouse mappings are informational in that mode.

## Implemented defaults

The main page shows these original icons and editable mappings:

| Numbered key | Tap | Hold |
| --- | --- | --- |
| 1 | Create Sketch | Press Pull |
| 2 | Extrude | Draft |
| 3 | Revolve | Loft |
| 4 | Fillet | Chamfer |
| 5 | Hole | Shell |

When MitCad reports an active sketch, including a Sketch command panel, the LCD
switches to these defaults:

| Numbered key | Tap | Hold |
| --- | --- | --- |
| 1 | Line | 3-Point Arc |
| 2 | Rectangle | Slot |
| 3 | Circle | Trim |
| 4 | Dimension | Offset |
| 5 | Project | Mirror |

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
- Physical 90° base keys rolled clockwise and counterclockwise by one quarter
  turn each, smoothly and with the box centered; MitCad remained responsive.
- Physical FRONT/RIGHT taps and their BACK/LEFT holds, plus TOP's BOTTOM hold,
  reached the named view once each with smooth fitted transitions and MitCad
  responsive.
- Physical FIT and Isometric each ran once with a smooth fitted transition and
  MitCad responsive. Together with TOP and the two 90° keys, the dedicated
  view-button set has passed on the disposable box.

## Physical completion gate

1. Complete the Sketch check: verify keys 2–5 on tap/hold, prompt LCD switching
   during Project, Offset, and Mirror panels, and the return to the main page
   when the sketch closes. The ten command IDs and context signal have already
   passed live MCP checks; physical key 1 on tap/hold has also passed.
2. Check all six cap axes, rest, mode buttons, sensitivity keys, foreground
   switching away and back, device unplug/replug, bridge restart, and sustained
   use. No motion or button action may occur twice.
3. Switch to Native mode only after turning MitCad's own device input on, and
   verify the banner and effective ownership. Return to MCP Bridge with native
   input off for the default button page. Save and restart OpenSPMouse; verify
   the user's chosen mode and mappings persist.

Do not mark MitCad complete until these physical checks pass. Windows 10 device
testing is a separate release gate because no Windows 10 computer is currently
available. [MitCad MCP documentation](https://github.com/mitcad/Mitcad/blob/main/docs/mcp.md)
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
