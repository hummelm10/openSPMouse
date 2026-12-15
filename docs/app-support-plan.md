# Application support plan

Finish one application before expanding the next. The order is **Autodesk Fusion → MitCad → SolidCraft**. A profile and its LCD function page are developed and tested together. Generic keyboard and mouse profiles remain available for other applications; six-axis navigation needs a named adapter.

## Completion gate for each application

- All six cap axes respond continuously with the intended directions and sensitivity. Motion stops at rest, recovers after unplug/replug, and never runs twice.
- Physical buttons run their assigned short and long actions once. The five LCD function keys show the same labels and icons as their active mappings. Bundled default icons are original and can be replaced with user-selected images.
- Foreground changes select the right profile and refresh the physical LCD and preview. A context page changes mappings only when the application exposes a reliable context signal.
- The application stays responsive during sustained use and after reconnecting the device or bridge. Tests cover protocol parsing, profile fallback, context changes when supported, and button edges; a person verifies the actual viewport and LCD.

## 1. Autodesk Fusion — current focus

**Verified:** the private add-in and desktop bridge provide smooth six-axis motion on this Windows 11 machine; Fusion remained responsive during a sustained live test. The physical LCD switches between the Design and Sketch pages with the bundled original icons, numbered key 1 starts Line in a sketch, and leaving the sketch restores Design. Fit animates smoothly. Directional view transitions still jumped in the last live test. The add-in is kept in the separate private repository.

**Finish in this pass:**

1. **Implemented, live page verified:** seed an editable Fusion profile and a design LCD page: F1 Fit, F2 Top (hold Bottom), F3 Front (hold Back), F4 Right (hold Left), F5 Isometric. Bundle original default icons for these actions. Keep user mappings and images when upgrading an existing profile.
2. **Implemented, context and Line verified:** detect an active sketch through Fusion's [active edit object](https://help.autodesk.com/cloudhelp/ENU/Fusion-360-API/files/core_Application_activeEditObject.htm). Switch F1–F5 to Line, Rectangle, Circle, Dimension, and Project using [Autodesk's documented shortcuts](https://help.autodesk.com/cloudhelp/ENU/Fusion-GetStarted/files/GUID-F0491540-0324-470A-B651-2238D0EFAC30.htm), with original default icons. Restore the design page when sketch editing ends; expose both pages in the mapping GUI and LCD preview.
3. **In progress:** finish the view-key behavior: smooth view transitions, Fit that frames the model and recenters as expected, and secondary long-hold actions. Preserve the smooth cap response and keep Fusion clickable.
4. Test entering and leaving a sketch repeatedly, all five keys on both pages, all axes, reconnects, and sustained navigation with the legacy integration absent. Verify installed private add-in and bundle hashes against their source commits.

**Exit:** the user confirms the design and sketch pages on the physical LCD, the matching commands in Fusion, and stable viewport behavior.

## 2. MitCad

**Verified:** with MitCad's direct device input off, the OpenSPMouse MCP bridge moved all axes smoothly and sent FIT/TOP once. MitCad's native input also moved the cap, but its default SpacePilot Pro button assignments did not match OpenSPMouse's TOP mapping.

**After Fusion exits its gate:**

1. Seed the MitCad profile and editable F1–F5 page. Define the default view and long-hold actions, then verify their actual MitCad command IDs.
2. Keep the explicit Native/MCP choice. Make the chosen mode and the required MitCad device switch clear at runtime; verify that switching modes never doubles motion or button actions. Preserve the user's current MCP choice on upgrade.
3. Test every cap axis, base and LCD function keys, short/long actions, foreground changes, reconnects, and a sustained MitCad session. Add a context page only if MitCad exposes a reliable editing state through its local interface.

**Exit:** motion, buttons, labels, and mode switching pass the completion gate in a live model.

## 3. SolidCraft

**Verified:** its device-app bridge followed pan, zoom, and all three rotations continuously with a model open, and SolidCraft stayed responsive.

**After MitCad exits its gate:**

1. Seed the SolidCraft profile and editable F1–F5 page; verify view commands and long-hold actions against its documented bridge.
2. Test all axes, base and LCD function keys, labels/images, foreground changes, bridge restart, device reconnect, and sustained navigation. Add context pages only for states the bridge can report reliably.

**Exit:** the physical device and LCD pass the completion gate in a live SolidCraft model.

## Personal release and later LCD applet

The personal release needs all three application gates, the core button/profile/import/LCD tests, and a private Fusion bundle that records both commit IDs. The [installer plan](installer-plan.md) tracks the separate clean-machine WinUSB/signing gate. A Windows 10 physical-device pass remains pending because no Windows 10 PC is available.

After the application gates, add an optional **Picture Viewer** LCD page for user-selected images and slideshows. Its screen-protection choices should include timed image changes or small position shifts, optional dimming/blanking after inactivity, and a user-controlled return to the function page. Keep the saved brightness preference, including 100% at launch when chosen. Use original or user-supplied images; do not ship vendor applets or artwork.

## Contributor integration guide — final milestone

Before inviting new application adapters, publish `docs/adapter-development.md` with a repeatable path from a documented app API to a tested profile. It should cover:

- The adapter contract: six-axis frame units, axis order and signs, motion rest, HID button press/release and hold semantics, view commands, connection state, and reconnect behavior.
- Foreground executable/process matching, supported context events and fallback when context is unavailable, and how starter profiles, default labels, original icons, and user overrides are registered.
- The local transport boundary: loopback or process-local endpoints only, peer authentication or an explicit trust decision where applicable, message validation, and limits on commands that can be issued to the target app.
- Mock protocol fixtures and automated tests, followed by live acceptance for all axes, short/long buttons, context/page changes, duplicate-free routing, disconnects, and sustained responsiveness.
- Licensing and clean-room rules: original code and artwork, no vendor driver or SDK code reuse, GPL-3.0-only core, and a separately reviewed exception for any proprietary-host add-in. Use Fusion, MitCad, and SolidCraft as worked examples once their gates above are complete.
