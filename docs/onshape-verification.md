# Experimental Onshape verification

This December 17, 2026 check used Chrome 159.0.8154.59 on Windows 11
(build 26300) and a source-built OpenSPMouse desktop app. It is a
source-build check for browser-tab identity and a Part Studio
shortcut starter, not an Onshape navigation release. The browser extension is
loaded unpacked in the same Chrome profile as a disposable signed-in Onshape
Part Studio. Its native host uses a per-user registration. No document URL,
document ID, or page content is forwarded to the desktop app.

| Check | Windows 11 development PC result |
| --- | --- |
| Chrome extension and native host | Passed: the exact Chrome extension ID was allowlisted in the local host, and the diagnostic pipe received active and inactive version-2 signals. |
| Onshape document versus inactive tab | Passed: a focused Part Studio produced an active signal; switching focus cleared it. The dashboard is excluded by the URL filter in automated tests. |
| Two Chrome windows | Passed: the physical LCD and desktop profile followed Onshape → Global → Onshape across the two windows. The browser identity is tied to the focused window, not to `chrome.exe` alone. |
| Switching delay | The first two-heartbeat version felt slow. A short confirmation after tab/window changes made the LCD switch noticeably quicker in a live retest. |
| Numbered shortcut keys | In the December 18 preview.14 retest, Part Studio taps 1–5 started Create Sketch, Extrude, Revolve, Fillet, and Search tools once each. Holds 1–5 performed Undo, Redo, Copy, Paste, and Shortcut toolbar once each. The LCD labels/icons matched. Assembly key 1, 2, and 5 tap/hold pairs worked, as did key 4 hold. Key 3 tap/hold and key 4 tap remain inconclusive with only one object in the test assembly. |
| Dedicated base views | The user tested the configured view keys, including tap and hold, in the disposable Part Studio and reported that they work. The 90° roll keys are explicitly unassigned because [Onshape's published shortcuts](https://cad.onshape.com/help/Content/Home/keyboard_shortcuts_and_hotkeys.htm) do not provide the same camera roll. |
| Part Studio, Assembly, Drawing context | Preview.14 supplies editable manual pages for all three types. Selecting and saving Assembly keeps that page selected across Onshape tabs; it does not detect the tab type. The Drawing page appeared and Note started once; the other Drawing actions need a more conclusive test document. Per-element saved page selection is implemented in source and has not passed a live check. |
| Mouse-gesture motion experiment | Failed as a usable integration on Windows 11: a disposable Part Studio moved inconsistently, the ordinary pointer drifted, and the user observed an apparent click. The final 25-second diagnostic run recorded 459 cap frames, six synthetic drags, 50 pointer moves, and five wheel sends; those counts do not establish smooth camera navigation. Live injection is now disabled in source. |
| Six-axis Onshape motion | Not implemented. The site profile supplies button shortcuts only; the mouse-gesture experiment cannot provide continuous roll or simultaneous pan and rotation. |
| Ordinary mouse responsiveness | During December 18 shortcut checks, the MX Master 3S pointer became intermittently jerky with the installed preview.14 app running; the waves stopped while OpenSPMouse was closed. A source build with `--diagnostic-no-display` still felt very laggy, so full-frame WinUSB output is not necessary to reproduce it. The Bolt receiver was then moved from a hub to a motherboard port; a restart and connected-device comparison are pending. The cause is unresolved and remains a release check. |

Before offering Onshape support in an installer, test each tap and hold action,
view shortcut, Chrome/Edge restart, multiple profiles and windows, device
reconnect, and sustained use. A permitted continuous six-axis adapter must
pass its own physical verification and distribution review. Chrome's normal
Windows extension distribution requires a Chrome Web Store listing; see the
[optional installer plan](installer-plan.md#optional-onshape-browser-support).
The prepared [vendor inquiry](onshape-integration-inquiry.md) is a draft only;
it has not been sent or answered.

The apparent click has a plausible cause in the experiment: it begins a
synthetic right- or middle-button drag for as little as one pixel of movement,
then releases the button at cap rest. Such a short motion can remain below a
drag threshold and act like a click. Relative mouse events also move the real
Windows pointer, explaining the observed drift. This is an experiment failure,
not a completed Onshape adapter; it stays out of installers and releases.

## Onshape completion gate for 1.0

Record each physical result with the browser version, Windows version, test
document type, core commit, and extension/native-host commit. The checks above
remain partial evidence; they do not establish complete navigation.

1. **Motion:** in a disposable Part Studio and Assembly, check each of six cap
   axes, mixed axes, dead zone, invert and speed controls, Dominant/Pan-Zoom/
   Rotation mode buttons, and smooth motion that stops at rest. Confirm the
   ordinary mouse remains usable. The prototype must not claim simultaneous
   six-axis motion if it only serializes mouse gestures. This is pending.
2. **Ownership:** only the focused Onshape document receives motion and mapped
   buttons. Switch to another tab, another Chrome window, another browser
   profile, and a non-browser app; each must stop Onshape motion immediately
   and show the correct LCD profile. Test Chrome first and Edge only if Edge
   support is advertised. Two same-profile Chrome windows passed for profile
   switching, but motion and multiple profiles remain pending.
3. **Buttons and contexts:** test all five numbered tap/hold pairs, dedicated
   view keys and their holds, and any assigned mode keys against the active LCD
   labels/icons. Check Part Studio, Assembly, Drawing, and sketch editing
   separately. Preview.14 uses a saved manual context selector; verify that it
   changes both the live LCD and numbered keys, and test the unknown-context
   fallback. Part Studio's ten numbered actions, Assembly keys 1, 2, and 5
   tap/hold plus key 4 hold, and the configured base view shortcuts have passed
   so far.
4. **Recovery and endurance:** restart the browser, extension, native host,
   desktop app, and USB device independently. Confirm each recovers without
   stale input or duplicate motion; leave a disposable document active for at
   least a minute of intermittent use. These checks are pending.
5. **End-user installation:** install the core and optional native host from a
   clean Windows 10 x64 and Windows 11 x64 state, then install the extension
   from its reviewed browser-store listing in the chosen browser profile.
   Verify a clear missing-extension/host status, exact per-user host allowlist,
   no Onshape motion when the extension is absent, upgrade preservation, and
   cleanup of only app-owned host registrations. The current unpacked extension
   and manual host setup are development-only.
6. **Release review:** use only an authorized integration path. Onshape's
   [terms](https://www.onshape.com/en/legal/terms-of-use) restrict reverse
   engineering and impose API conditions for access outside its unmodified
   client. Do not include an implementation of its internal 3D mouse service
   protocol in a release without an authorization and terms review. Do not
   label Onshape complete while motion, distribution, or these live checks are
   open.
