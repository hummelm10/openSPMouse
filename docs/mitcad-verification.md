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

## Physical completion gate

1. On the current installed build, check the LCD main page and all five tap and
   five hold actions, including correct labels, large/small icons, and one
   action per press. Cancel each tool before the next.
2. Enter and leave a sketch; check prompt LCD switching and the ten Sketch
   actions. A tool's expected selection prompt counts as starting. The LCD
   must stay on Sketch during Project, Offset, and Mirror panels.
3. Check both 90° base keys for direction, one quarter-turn, preserved framing,
   and responsiveness. Check the other base view keys and view holds.
4. Check all six cap axes, rest, mode buttons, sensitivity keys, foreground
   switching away and back, device unplug/replug, bridge restart, and sustained
   use. No motion or button action may occur twice.
5. Switch to Native mode only after turning MitCad's own device input on, and
   verify the banner and effective ownership. Return to MCP Bridge with native
   input off for the default button page. Save and restart OpenSPMouse; verify
   the user's chosen mode and mappings persist.

Do not mark MitCad complete until these physical checks pass. Windows 10 device
testing is a separate release gate because no Windows 10 computer is currently
available. [MitCad MCP documentation](https://github.com/mitcad/Mitcad/blob/main/docs/mcp.md)
describes `ui_navigate`, `ui_command`, `ui_state`, and `ui_camera`.
