# Adding an application integration

An ordinary application profile needs no code. In OpenSPMouse, add a profile by
browsing to the application's executable or entering its executable name, then
map keyboard and mouse actions in **Buttons**. That profile can exist before
the application is installed. Continuous six-axis navigation, native view
commands, and context-aware tool pages require an application-specific adapter.

Adapters currently ship as code in the Windows core application; there is no
stable binary plug-in API. Start with an application API that can navigate its
viewport and, for tool pages, report a reliable editing state. Record the target
application version and the documentation or observations behind each command
ID. For browser CAD, the browser executable alone does not identify the active
site or tab. A browser adapter needs a verified active-tab signal before it can
own motion or show that site's profile.

## Input and ownership contract

| Input | Contract at the adapter boundary |
| --- | --- |
| Motion | [MotionFrame](../src/OpenSPMouse.Core/MotionFrame.cs) contains Tx, Ty, Tz, Rx, Ry, Rz in that order. Each is normalized from -1 to 1 after profile dead zone, sensitivity, enable, inversion, and dominant-axis controls. These are not millimetres, degrees, or camera deltas. Convert units, axis signs, and timing at the application boundary and test each direction in a live viewport. |
| Rest and focus loss | Send MotionFrame.Zero when the cap returns to rest, the target loses focus, the bridge disconnects, or the app exits. Clear stale motion before a new connection takes ownership. Do not replay old movement after reconnect. |
| Buttons | [ButtonEvent](../src/OpenSPMouse.Core/ButtonEvent.cs) carries a one-based HID key and a down/up edge. The desktop app resolves the active profile, short/long actions, and [500 ms hold threshold](../src/OpenSPMouse.Core/ButtonGestureTracker.cs). Numbered keys 13–17 have dedicated second-action reports 18–22, which [map to their held actions](../src/OpenSPMouse.Core/SpacePilotProFunctionKeyMap.cs). An adapter should forward only buttons with no OpenSPMouse mapping, if the target API supports raw button events. Preserve both edges and clear held state on disconnect. |
| Commands | A ButtonActionKind.AppCommand stores a target command ID. [IntegrationManager.ExecuteAppCommandAsync](../src/OpenSPMouse.App/Integrations/IntegrationManager.cs) returns Accepted, Sent, Failed, Unconfirmed, or Unavailable. Report what the target actually acknowledged; a network write alone is not proof that a tool opened. Include fitted standard views and clockwise/counterclockwise quarter-turns where the API permits them. |
| Context | Emit a stable, short context ID such as mycad.sketch only when the app provides a trustworthy signal. Empty or unknown context falls back to the application page. Context changes must not change the device's selected LCD applet. |

Give the target application exactly one owner for cap motion and button
commands. If it reads the SpacePilot directly, add an explicit native mode or
instruct users to turn that input off while OpenSPMouse owns the bridge. Send a
zero frame and release pending buttons when switching owners. Motion should
stop at rest even if reports are lost.

## Implementation path

1. **Identify the process.** [ProfileDocument.ForExecutable](../src/OpenSPMouse.Core/Profiles/ProfileDocument.cs)
   selects a profile by exact executable path first, then filename, then
   Global. [ApplicationProfileRegistration](../src/OpenSPMouse.App/ApplicationProfileRegistration.cs)
   supports user-created profiles. A stock profile should use a basename so
   different install locations work. Foreground detection lives in
   MainWindow.UpdateForegroundProfile; native routing is currently explicit
   in [IntegrationManager.SetActiveProcess](../src/OpenSPMouse.App/Integrations/IntegrationManager.cs).
   Add a precise target match and avoid claiming an unrelated process with a
   similar name. For a browser target, add a verified active-tab identity
   signal rather than matching a browser executable alone. Website profiles use
   `ProfileDocument.ForForegroundTarget` with a canonical HTTPS origin and
   Chrome or Edge foreground executable. The experimental Onshape source under
   `experiments/onshape-browser/` shows a narrow active-document signal; it is
   not a general browser plug-in API or a released navigation adapter.
2. **Implement and wire the transport.** Follow the closest bridge under
   [the Integrations directory](../src/OpenSPMouse.App/Integrations):
   [FusionBridge](../src/OpenSPMouse.App/Integrations/FusionBridge.cs) for a
   companion add-in over loopback, [MitCadMcpBridge](../src/OpenSPMouse.App/Integrations/MitCadMcpBridge.cs)
   for a documented local CLI, or [SolidCraftBridge](../src/OpenSPMouse.App/Integrations/SolidCraftBridge.cs)
   and [SolidCraftControlClient](../src/OpenSPMouse.App/Integrations/SolidCraftControlClient.cs)
   for separate motion and tool channels. Start and dispose the bridge from
   IntegrationManager; route motion only while its target is active. Expose
   connection and context changes so desktop status and LCD refresh.
3. **Convert motion at the boundary.** The existing
   [axis controls](../src/OpenSPMouse.Core/Profiles/ProfileDocument.cs) operate
   on normalized device values. Map them to the target API's pan, zoom, and
   rotation convention after those controls. Use a bounded update rate, avoid
   accumulating stale frames, and stop a view animation when the cap takes
   over. Test push/pull, left/right, up/down, and all three rotations
   independently; names alone do not establish direction.
4. **Add commands and contexts.** Give each supported view and tool an
   application command ID. Validate incoming IDs before calling the target
   API. Define editable [ButtonBinding](../src/OpenSPMouse.Core/Profiles/ProfileDocument.cs)
   entries for the five numbered keys, with both tap and hold actions. Use
   [ProfileContextDefinition](../src/OpenSPMouse.Core/Profiles/ProfileContextDefinition.cs)
   for supported tabs or edit modes; the resolver inherits an unset context
   key from the application page, then Global. Put the currently edited
   context first in [ActionPresetCatalog](../src/OpenSPMouse.App/ActionPresetCatalog.cs)
   so commands with similar names, such as solid and surface Extrude, are
   distinguishable in the dropdown. Keep LCD labels brief and give each stock
   action an original icon under src/OpenSPMouse.App/Assets/ButtonIcons.
5. **Preserve existing profiles.** Stock profiles are created and migrated in
   [ProfileDocument](../src/OpenSPMouse.Core/Profiles/ProfileDocument.cs) and
   [ProfileStore](../src/OpenSPMouse.Core/Profiles/ProfileStore.cs). If a new
   release adds defaults, advance the schema and migrate only missing bindings
   or exact known stock values. Never overwrite a user's edited or deliberately
   removed action, icon, axis setting, or context. A new stock profile must
   still load when its CAD application is absent.

The function-key LCD renderer reads the same resolved profile and context used
for button dispatch. Do not write USB frames from an adapter. The
[LcdAppletController](../src/OpenSPMouse.Core/Display/LcdAppletController.cs)
owns Picture Viewer, Clock, and the on-device chooser separately from CAD
routing.

## Local transport boundary

Use a process-local connection or bind to loopback only. A loopback address
restricts remote access but does not authenticate another local process. If
the target supplies a per-launch token or authenticated API, use it. Otherwise
make the local trust assumption explicit in the design and restrict commands
to a small allowlist. Validate message type, version, sizes, numeric ranges,
context IDs, and command IDs before acting. Set timeouts and bounded queues;
drop obsolete motion, not a pending button-up or tool result. Clear session
queues and pending acknowledgements on disconnect so a new target instance
cannot receive an old command. Never turn a profile command value into a
shell command or an arbitrary script path.

SolidCraft illustrates two channels: a device-app bridge for motion and an
authenticated control channel for tools and context. MitCad uses its documented
MCP CLI over stdio and an explicit Native/MCP ownership choice. Fusion uses a
separate private add-in that applies camera updates and acknowledges tool
requests over a loopback bridge. These are examples of adapter shapes, not a
universal CAD protocol. See the [application plan](app-support-plan.md) and
the [Fusion](fusion-verification.md), [MitCad](mitcad-verification.md), and
[SolidCraft](solidcraft-verification.md) verification notes.

## Verification before offering a stock profile

- Use mock protocol fixtures to test parsing, rejected or malformed messages,
  command result states, context fallback, button edges and holds, motion
  rest, disconnect, and reconnect. Keep private credentials, user designs, and
  raw captures out of the repository.
- In a disposable design, confirm all six physical cap directions, stationary
  rest, sensitivity, inversion and mode controls, short and long actions, view
  commands, page labels/icons, foreground changes, and context entry/exit.
  Each action should happen once. Test both a running and an absent target app.
- Unplug/reconnect the SpacePilot, restart the target app or add-in, restart
  OpenSPMouse, and use the integration for a sustained session. Check that
  motion and buttons stop promptly on disconnection and resume without
  duplicate control or UI hangs. Record the app and Windows versions tested.

Only original code and artwork may enter this repository. Do not copy vendor
drivers, SDK code, binaries, or vendor profile defaults. The core is
GPL-3.0-only. A separately distributed add-in hosted by proprietary software
needs its own license and distribution review; the private Fusion add-in has a
narrow linking exception and must stay out of the core repository.
