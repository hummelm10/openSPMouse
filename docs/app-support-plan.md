# Application support plan

Finish each stage before expanding the next. The order is **Autodesk Fusion → LCD applets → MitCad → SolidCraft**. Explore Onshape's integration path now, but defer its implementation until after SolidCraft. A profile and its LCD function page are developed and tested together. Generic keyboard and mouse profiles remain available for other applications; six-axis navigation needs a named adapter.

## Completion gate for each application

- All six cap axes respond continuously with the intended directions and sensitivity. Motion stops at rest, recovers after unplug/replug, and never runs twice.
- Physical buttons run their assigned short and long actions once. The five LCD function keys show the same labels and icons as their active mappings. Bundled default icons are original and can be replaced with user-selected images.
- Foreground changes select the right profile and refresh the physical LCD and preview. A context page changes mappings only when the application exposes a reliable context signal.
- The application stays responsive during sustained use and after reconnecting the device or bridge. Tests cover protocol parsing, profile fallback, context changes when supported, and button edges; a person verifies the actual viewport and LCD.

## 1. Autodesk Fusion — verification follow-up

**Verified:** the private add-in and desktop bridge provide smooth six-axis motion on this Windows 11 machine; Fusion remained responsive during a sustained live test and the add-in started automatically on a Fusion restart. The physical LCD switches between Design and Sketch with bundled original icons. The initial Design view buttons and their assigned held views ran once, animated smoothly, and fit the model in live tests. All five Sketch shortcuts started the intended tools, and leaving the sketch restored Design. The new Solid tool page launched Create Sketch, Extrude, Revolve, Fillet, and Hole once each while Fusion stayed responsive; the physical LCD followed Solid, Surface, and Mesh tab changes. The Buttons editor showed named actions, icon thumbnails, and restored a changed icon in a live check. With the editor in front, the physical LCD and preview followed a manual Solid-to-Surface page selection, then resumed Fusion's live Mesh page on return. The three compact mode icons changed in the verified physical button order. After saving the schema 6 profile, a desktop-app restart restored the Fusion page, the chosen 100% brightness, and smooth cap motion. The add-in is kept in the separate private repository.

**Revised Design-page target:** Fusion's dedicated SpacePilot base keys already provide the camera views. Replace the numbered Design view defaults with **tool-focused pages for every Design toolbar tab Fusion exposes**. Detect the active tab through Fusion's public `UserInterface.activeToolbarTab` and stable tab ID, with Sketch editing taking priority. Seed useful editable tool commands and original icons for each tab; leave view commands on the base keys. Discover native command IDs from the installed Fusion API and validate them before assigning defaults. An unknown or unavailable tab signal falls back to a safe generic Design page. Preserve user-customized mappings on upgrade.

**Finish in this pass:**

1. **Implemented; remaining tabs need live command checks:** seed editable tap and hold tool pages for all 16 detected Design tabs. The Solid tab begins with Create Sketch, Extrude, Revolve, Fillet, and Hole on taps and Press Pull, Sweep, Loft, Chamfer, and Shell on holds. Bundled icons are original, and schema migration keeps user mappings and images. Nine tabs were hidden during the toolbar capture, so their commands need a context and license check before they count as live verified.
2. **Implemented and live verified:** detect an active sketch through Fusion's [active edit object](https://help.autodesk.com/cloudhelp/ENU/Fusion-360-API/files/core_Application_activeEditObject.htm). Switch F1–F5 to Line, Rectangle, Circle, Dimension, and Project using [Autodesk's documented shortcuts](https://help.autodesk.com/cloudhelp/ENU/Fusion-GetStarted/files/GUID-F0491540-0324-470A-B651-2238D0EFAC30.htm), with original default icons. Restore the design page when sketch editing ends; expose both pages in the mapping GUI and LCD preview.
3. **Implemented and live verified:** all numbered Design view actions were verified before replacement by tool pages. Their smooth camera behavior remains on the dedicated base keys. The physical clockwise and counterclockwise 90° roll keys (HID 9 and 10) each moved the Fusion view smoothly once, with Fusion responsive afterward.
4. **Editor preview, restart, and device reconnect live verified; remaining endurance checks pending:** the selected app/context page appears on the physical LCD while editing and refreshes automatically; foreground routing resumes on return to Fusion. After saving and restarting, the current page, 100% brightness, and smooth motion returned. On repeated device reconnects, input and LCD statuses recovered, Fusion motion resumed smoothly, and a delayed full-frame resend corrected an occasional split first LCD image without a button press. Repeat sketch entry/exit and bridge reconnects, then verify sustained navigation with the legacy integration absent. Verify the installed private add-in and personal bundle hashes against their source commits.
5. **Implemented; wider live checks pending:** all five numbered keys have held defaults and smaller original icons on every stock Fusion page, including Sketch. The Solid page's Press Pull, Sweep, Loft, Chamfer, and Shell holds each started once with Fusion responsive; all five smaller icons appeared on the physical LCD. Sketch holds for 3-Point Arc and Trim and Surface holds for Ruled and Offset also started once, with their context pages visible. Camera views stay on the dedicated base keys. Schema 7 upgraded exact stock bindings, and schema 8 corrected the Direct Mesh Editing F1 hold to Measure; both preserve customized or removed mappings. Generic Global holds are Undo, Redo, Copy, Paste, and Cut; SolidCraft inherits those until its own page is built. MitCad has its own main and Sketch holds.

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

**Verified:** its device-app bridge followed pan, zoom, and all three rotations continuously with a model open, and SolidCraft stayed responsive.

**Next:**

1. Seed the SolidCraft profile and editable F1–F5 tap/hold page with original icons; check the chosen button actions and standard views against its documented device-app bridge.
2. Implement the physical 90° keys using the bridge's documented roll message, then verify direction, angle, and behavior when horizon lock or sketch rotation restrictions are enabled.
3. Test all axes, base and LCD function keys, labels/images, foreground changes, bridge restart, device reconnect, and sustained navigation. Add context pages only for states the bridge can report reliably.

**Exit:** the physical device and LCD pass the completion gate in a live SolidCraft model.

## Personal release and later Onshape research

The personal release needs all three application gates, the LCD applets, the core button/profile/import/LCD tests, and a private Fusion bundle that records both commit IDs. The Global page now has five original-icon mouse defaults for unassigned apps. The LCD header shows Dominant axis, Pan/Zoom, and Rotation states; their physical buttons were confirmed as HID 29, 28, and 27. The [installer plan](installer-plan.md) tracks the separate clean-machine WinUSB/signing gate. A Windows 10 physical-device pass remains pending because no Windows 10 PC is available.

Onshape is a later integration candidate. Its [feasibility note](onshape-feasibility.md) records the browser-profile architecture needed now and the unresolved native six-axis input path. Do not claim working Onshape navigation until a supported path passes a live test.

## Contributor integration guide — final milestone

Before inviting new application adapters, publish `docs/adapter-development.md` with a repeatable path from a documented app API to a tested profile. It should cover:

- The adapter contract: six-axis frame units, axis order and signs, motion rest, HID button press/release and hold semantics, view commands, connection state, and reconnect behavior.
- Foreground executable/process matching, supported context events and fallback when context is unavailable, and how starter profiles, default labels, original icons, and user overrides are registered.
- The local transport boundary: loopback or process-local endpoints only, peer authentication or an explicit trust decision where applicable, message validation, and limits on commands that can be issued to the target app.
- Mock protocol fixtures and automated tests, followed by live acceptance for all axes, short/long buttons, context/page changes, duplicate-free routing, disconnects, and sustained responsiveness.
- Licensing and clean-room rules: original code and artwork, no vendor driver or SDK code reuse, GPL-3.0-only core, and a separately reviewed exception for any proprietary-host add-in. Use Fusion, MitCad, and SolidCraft as worked examples once their gates above are complete.
