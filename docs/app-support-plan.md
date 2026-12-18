# Application support plan

The development order is **Autodesk Fusion → LCD applets → MitCad → SolidCraft → Onshape research → FreeCAD**. The first four implementations are in place. Their remaining physical checks stay open for the final release pass, as requested; an untested action is not recorded as passed. FreeCAD is the next named application to develop. A profile and its LCD function page are developed together. Generic keyboard and mouse profiles remain available for other applications; six-axis navigation needs a named adapter.

## Completion gate for each application

- All six cap axes respond continuously with the intended directions and sensitivity. Motion stops at rest, recovers after unplug/replug, and never runs twice.
- Physical buttons run their assigned short and long actions once. The five LCD function keys show the same labels and icons as their active mappings. Bundled default icons are original and can be replaced with user-selected images.
- Foreground changes select the right profile and refresh the physical LCD and preview. A context page changes mappings only when the application exposes a reliable context signal.
- The application stays responsive during sustained use and after reconnecting the device or bridge. Tests cover protocol parsing, profile fallback, context changes when supported, and button edges; a person verifies the actual viewport and LCD.

## 1. Autodesk Fusion — verification follow-up

**Verified:** the separate add-in and desktop bridge provide smooth six-axis motion on this Windows 11 machine; Fusion remained responsive during a sustained live test and the add-in started automatically on a Fusion restart. The physical LCD switches between Design and Sketch with bundled original icons. The initial Design view buttons and their assigned held views ran once, animated smoothly, and fit the model in live tests. All five Sketch shortcuts started the intended tools, and leaving the sketch restored Design. The new Solid tool page launched Create Sketch, Extrude, Revolve, Fillet, and Hole once each while Fusion stayed responsive; the physical LCD followed Solid, Surface, and Mesh tab changes. The Buttons editor showed named actions, icon thumbnails, and restored a changed icon in a live check. With the editor in front, the physical LCD and preview followed a manual Solid-to-Surface page selection, then resumed Fusion's live Mesh page on return. The three compact mode icons changed in the verified physical button order. After saving the schema 6 profile, a desktop-app restart restored the Fusion page, the chosen 100% brightness, and smooth cap motion. The add-in is kept in its separate repository.

**Revised Design-page target:** Fusion's dedicated SpacePilot base keys already provide the camera views. Replace the numbered Design view defaults with **tool-focused pages for every Design toolbar tab Fusion exposes**. Detect the active tab through Fusion's public `UserInterface.activeToolbarTab` and stable tab ID, with Sketch editing taking priority. Seed useful editable tool commands and original icons for each tab; leave view commands on the base keys. Discover native command IDs from the installed Fusion API and validate them before assigning defaults. An unknown or unavailable tab signal falls back to a safe generic Design page. Preserve user-customized mappings on upgrade.

**Finish in this pass:**

1. **Implemented; remaining tabs need live command checks:** seed editable tap and hold tool pages for all 16 detected Design tabs. The Solid tab begins with Create Sketch, Extrude, Revolve, Fillet, and Hole on taps and Press Pull, Sweep, Loft, Chamfer, and Shell on holds. Bundled icons are original, and schema migration keeps user mappings and images. Nine tabs were hidden during the toolbar capture, so their commands need a context and license check before they count as live verified.
2. **Implemented and live verified:** detect an active sketch through Fusion's [active edit object](https://help.autodesk.com/cloudhelp/ENU/Fusion-360-API/files/core_Application_activeEditObject.htm). Switch F1–F5 to Line, Rectangle, Circle, Dimension, and Project using [Autodesk's documented shortcuts](https://help.autodesk.com/cloudhelp/ENU/Fusion-GetStarted/files/GUID-F0491540-0324-470A-B651-2238D0EFAC30.htm), with original default icons. Restore the design page when sketch editing ends; expose both pages in the mapping GUI and LCD preview.
3. **Implemented and live verified:** all numbered Design view actions were verified before replacement by tool pages. Their smooth camera behavior remains on the dedicated base keys. The physical clockwise and counterclockwise 90° roll keys (HID 9 and 10) each moved the Fusion view smoothly once, with Fusion responsive afterward.
4. **Editor preview, restart, and device reconnect live verified; remaining endurance checks pending:** the selected app/context page appears on the physical LCD while editing and refreshes automatically; foreground routing resumes on return to Fusion. After saving and restarting, the current page, 100% brightness, and smooth motion returned. On repeated device reconnects, input and LCD statuses recovered, Fusion motion resumed smoothly, and a delayed full-frame resend corrected an occasional split first LCD image without a button press. Repeat sketch entry/exit and bridge reconnects, then verify sustained navigation with the legacy integration absent. Verify the installed Fusion add-in and personal bundle hashes against their source commits.
5. **Implemented; wider live checks pending:** all five numbered keys have held defaults and smaller original icons on every stock Fusion page, including Sketch. The Solid page's Press Pull, Sweep, Loft, Chamfer, and Shell holds each started once with Fusion responsive; all five smaller icons appeared on the physical LCD. Sketch holds for 3-Point Arc and Trim and Surface holds for Ruled and Offset also started once, with their context pages visible. Camera views stay on the dedicated base keys. Schema 7 upgraded exact stock bindings, and schema 8 corrected the Direct Mesh Editing F1 hold to Measure; both preserve customized or removed mappings. Generic Global holds are Undo, Redo, Copy, Paste, and Cut; MitCad and SolidCraft have their own starter tool pages.

**Exit:** the user confirms the design and sketch pages on the physical LCD, the matching commands in Fusion, and stable viewport behavior.

The [Fusion verification log](fusion-verification.md) records the remaining live checks one at a time.

## LCD applets — after Fusion, before MitCad

The bezel-driven Function Page / Picture Viewer / Clock chooser and on-device Settings page are implemented independently of foreground CAD profile and motion routing. Picture Viewer rotates through a user-selected folder with simple transitions; Clock shows local time and date, confirmed on the physical LCD. Picture Viewer returned after physical unplug/replug and resumed its slideshow. Foreground changes left the slideshow running, and Back showed the current app's function page. The [LCD applet plan](lcd-applets-plan.md) records the completed first-phase checks.

## 2. MitCad

**Verified:** with MitCad's direct device input off, physical cap motion, main-page and Sketch taps and holds, dedicated views, 90° roll keys, mode buttons, foreground changes, USB reconnect, and MCP CLI recovery have passed without duplicate input. MitCad's native input also moved the cap, but its default SpacePilot Pro button assignments did not match OpenSPMouse's TOP mapping; the saved MCP Bridge profile keeps MitCad's direct input off. In a separate disposable MitCad 0.89.0 design, all 50 proposed Surface, Sheet Parts, Assembly, Build, and Manage tab commands appeared in the live MCP registry with `agents: true` and were accepted under suitable model conditions. Surface, Build, and Assembly each passed ten launch/cancel checks; nine Sheet Parts feature panels passed, while Create Sketch opened a plane picker canceled with Escape. Manage's Recompute All ran immediately, and its other nine commands were canceled. The original unsaved design was not changed.

**Implemented:** the editable MitCad profile has five tap and five hold tools with original icons for Solid, Surface, Sheet Parts, Assembly, Build, Manage, and Sketch. Solid inherits the existing main MitCad page; Sketch overrides the selected tab while editing, including during Sketch command panels. On Windows, the bridge reads the selected MitCad ribbon `TabItem` through UI Automation without activating it; MitCad's MCP `ui_state` supplies the Sketch signal. This was observed on MitCad 0.89.0 under Windows 11, so later Qt or MitCad changes need a compatibility check. Schema 12 adds the tab contexts, and schema 13 restores Manage in profiles saved by an early schema 12 test build; both preserve customized or removed main-page keys, other edits, and the saved Native/MCP choice. The runtime banner explains which application owns motion and buttons. MCP Bridge streams smooth camera poses for the dedicated views and 90° roll keys, with a fallback for older MCP capabilities.

**Windows 11 completion:** all six physical ribbon pages displayed their matching tap and hold labels. Sketch overrode Surface and returned to it on exit. Surface key 1 tap and hold launched the correct commands once. A one-minute mixed test across six tabs, cap axes, two numbered tools, FIT, and TOP stayed smooth, duplicate-free, and responsive. All 50 new tab commands were separately accepted through live MCP in disposable geometry; the main and Sketch tool pairs had already passed physically. The [MitCad verification log](mitcad-verification.md) records the evidence. Windows 10 and later MitCad versions need separate compatibility checks.

**Exit:** motion, buttons, labels, and mode switching pass the completion gate in a live model.

## 3. SolidCraft

**Earlier baseline:** the [device-app bridge](https://github.com/tangency-labs/solidcraft/blob/v0.65.0/docs/3d-mouse.md#device-apps-the-navigation-bridge) followed pan, zoom, and all three rotations continuously with a model open, and SolidCraft stayed responsive. This precedes the new tool/context work and does not close its physical gate.

**Architecture implemented; extended physical checks pending:** SolidCraft has two independent local channels and a separate master 3D mouse navigation switch. Under **Input → 3D mouse**, **Navigate with the 3D mouse** must be on even when the device-app bridge reports connected; **Navigate with a device app** connects to OpenSPMouse on port 8765 for motion. Under **Assistant → Agents through MCP**, **Let AI agents connect** opens the [authenticated control channel](https://github.com/tangency-labs/solidcraft/blob/v0.65.0/docs/control-protocol.md#token) for tool launches, selected-tab reads, fitted camera views, and quarter-turn roll keys. Preference changes need **Apply** or **OK** to persist. The starter profile has editable five-tap/five-hold pages with original icons for all visible Design tabs in SolidCraft 0.65.0 and for Sketch. Sketch takes priority while editing. Its `ui.start` opens mapped tools as ribbon actions would. The installed command registry and ribbon supplied the starter IDs; the 3D mouse bridge itself has no tool or context messages.

**Verified on Windows 11:** six-axis cap motion, Model and Sketch taps/holds, revised Surface keys 1–2, Sketch context return, dedicated fitted views, cap handoff during animation, and both 90° rolls passed in a disposable design. All eight additional Design pages followed SolidCraft's ribbon on the physical LCD; Assemble, Insert, and Inspect each passed all ten actions. The command audit found 100 unique stock IDs, with 90 enabled and 10 correctly gated on editing a sketch. Matching dialogs opened through `ui.start` for representative Assemble, Sheet Metal, Weldments, and Annotate actions.

**Deferred final-release checks:** physically verify the remaining revised Surface keys and Annotate, Manage, View, Sheet Metal, and Weldments actions, then mode controls, foreground page switching, bridge/app/device reconnects, and sustained use. Confirm the separate SolidCraft control setting persists after a normal restart. These buttons are provisionally assumed to work for development sequencing, not marked as verified. The [SolidCraft verification guide](solidcraft-verification.md) has the full default matrix and check results.

**Exit:** the physical device and LCD pass the [SolidCraft verification checklist](solidcraft-verification.md) in a live SolidCraft model, without duplicate movement or button actions.

## Release checks and Onshape development

Stable 1.0 needs the Fusion, MitCad, and SolidCraft application gates, the LCD applets, and the core button/profile/import/LCD tests. Core and Fusion have separate prerelease installers. A combined installer is for local testing only and is not a GitHub release. Verify the installed versions and source commits as a pair. The Global page has five original-icon mouse defaults for unassigned apps. The LCD header shows Dominant axis, Pan/Zoom, and Rotation states; their physical buttons were confirmed as HID 29, 28, and 27. The [installer plan](installer-plan.md) tracks the separate clean-machine WinUSB/signing gate. Windows 10 x64 compatibility remains a target, but a physical-device pass is pending because no Windows 10 PC is available. Microsoft's [.NET 10 support list](https://learn.microsoft.com/en-us/dotnet/core/install/windows#supported-versions) currently limits Windows 10 support to LTSC and Enterprise editions; the eventual support claim must reflect that limit and the test results.

Onshape remains an experimental integration. Preview.15 includes editable
Part Studio, Assembly, and Drawing button/LCD pages; its browser identity
extension and native host remain unpacked development tools outside the
installer. In a disposable Onshape document on Windows 11, saved page choices
followed all three tabs and an unrelated Chrome window. Rapid tab changes and
numbered key 1 started the matching tool once on each page. Part Studio's ten
numbered actions passed; several Assembly and Drawing actions remain
inconclusive or untested with the current one-object test document.

The documented-mouse-navigation experiment failed its live usability check:
motion was inconsistent, the Windows pointer drifted, and an apparent click
occurred. Its live injection is disabled. A separate opt-in keyboard fallback
passed initial physical Part Studio and Assembly pan, yaw, pitch, and zoom
checks in a source build without moving the ordinary pointer. Preview.16
includes the fallback, off by default, but its installed path is untested and
the browser extension and native host still require manual setup. It cannot
roll or combine axes. Focus
checks stopped it in unrelated windows, the browser address bar, and Onshape's
Search tools field. The reviewed public Onshape interfaces do not offer a
continuous camera setter; using the existing local 3Dconnexion protocol would
require a separate authorization and terms review. The [integration path](onshape-feasibility.md),
[verification log](onshape-verification.md), and unsent
[vendor inquiry draft](onshape-integration-inquiry.md) record the next steps.
Onshape is experimental and does not block stable 1.0 for the three named CAD
applications. Do not claim Onshape six-axis support until a permitted adapter
passes its physical and distribution checks. An optional shortcut-only browser
setup has its own installer and extension-store checks.

## 4. FreeCAD — next application

**Assessment: feasible, not yet implemented.** FreeCAD 1.1.3 is installed on the Windows 11 test machine at `C:\Program Files\FreeCAD 1.1\bin\freecad.exe`. Its [Python GUI camera API](https://freecad.github.io/SourceDoc/d3/df7/classGui_1_1View3DInventorPy.html) exposes camera orientation, fitted and standard views, redraw, and camera nodes. FreeCAD's [GUI command API](https://www.freecad.org/dev/academy/guides/commands/) can launch named tools, while a small [GUI add-on](https://www.freecad.org/dev/academy/guides/install/) can observe the active workbench and edit state. Camera updates must run on [FreeCAD's Qt GUI thread](https://www.freecad.org/dev/academy/guides/qt/). The existing OpenSPMouse profile/context resolver and LCD renderer can use those signals without a new device driver or display architecture.

**Input ownership is the first live question.** FreeCAD has its own Windows 3D-mouse path. Its [Windows Raw Input source](https://github.com/FreeCAD/FreeCAD/blob/main/src/Gui/3Dconnexion/GuiNativeEventWin32.cpp) recognizes multi-axis HID devices and lists SpacePilot Pro `046D:C629`, but labels that model's status unknown. FreeCAD also has a legacy SpaceMouse support preference. Test the installed version with the current `MI_01` HID and `MI_00` WinUSB bindings, with 3DxWare absent. Record whether FreeCAD already moves the view or handles keys, which preference selects that path, and whether OpenSPMouse would duplicate motion or buttons. Do not treat the source listing as a successful physical test.

**Implementation path:**

1. Verify FreeCAD's native motion and buttons first, one physical axis and button at a time. Provide an explicit Native/OpenSPMouse ownership choice if both paths are useful. In Native mode, FreeCAD owns motion and any keys it handles; OpenSPMouse must not issue duplicate actions. The eventual stock `freecad.exe` shortcut profile should load even when the add-on is absent or FreeCAD is not installed.
2. For full OpenSPMouse axis controls, mode buttons, view commands, and tool feedback, build an original GPL Python add-on using FreeCAD's user add-on layout and a narrow local bridge. Keep motion bounded and drop stale frames; queue camera and command calls onto the GUI thread. Validate and acknowledge named commands, clear motion on focus loss or disconnect, and avoid sending any camera updates while Native mode owns the device. Do not copy FreeCAD or 3Dconnexion source or artwork into the repository.
3. Match the foreground `freecad.exe` exactly. Report the active workbench and a verified Sketcher edit state to editable LCD pages. Start with Part Design and Sketcher, then add Part, Assembly, and other installed workbenches only after their command IDs and context signals are checked against the live app. Seed both tap and hold actions with original icons and preserve user edits through profile migration.
4. Offer the add-on as an optional, clearly explained install step when FreeCAD is present; install it in the user's FreeCAD add-on location rather than replacing FreeCAD files. Show a clear missing-add-on or disconnected status when Bridge mode is selected. Uninstall only OpenSPMouse's own add-on files.
5. Test all six axes, rest, speed/inversion/mode controls, tap and hold keys, standard views and 90° rolls, workbench and Sketcher transitions, foreground handoff, reconnects, and sustained responsiveness on a disposable FreeCAD document. Check the installed 1.1.3 build first, then a [current FreeCAD release](https://www.freecad.org/downloads/) separately. Record FreeCAD and Windows versions; Windows 10 physical testing remains open until a machine is available.

FreeCAD development is next. Its completion gate is the same as the other named applications above; it does not change the current stable 1.0 acceptance scope of Fusion, MitCad, and SolidCraft.

## Contributor integration guide

The [adapter development guide](adapter-development.md) gives contributors a repeatable path from a documented app API to a tested profile. It covers:

- The adapter contract: six-axis frame units, axis order and signs, motion rest, HID button press/release and hold semantics, view commands, connection state, and reconnect behavior.
- Foreground executable/process matching, supported context events and fallback when context is unavailable, and how starter profiles, default labels, original icons, and user overrides are registered.
- The local transport boundary: loopback or process-local endpoints only, peer authentication or an explicit trust decision where applicable, message validation, and limits on commands that can be issued to the target app.
- Mock protocol fixtures and automated tests, followed by live acceptance for all axes, short/long buttons, context/page changes, duplicate-free routing, disconnects, and sustained responsiveness.
- Licensing and clean-room rules: original code and artwork, no vendor driver or SDK code reuse, GPL-3.0-only core, and a separately reviewed exception for any proprietary-host add-in. Use Fusion, MitCad, and SolidCraft as worked examples once their gates above are complete.
