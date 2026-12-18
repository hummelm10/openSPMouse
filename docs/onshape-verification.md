# Experimental Onshape verification

These December 17–18, 2026 checks used Chrome 159.0.8154.59 on Windows 11
(build 26300) and a source-built OpenSPMouse desktop app. They cover
browser-tab identity, shortcuts, and a limited keyboard-navigation fallback,
not an Onshape six-axis release. The browser extension is loaded unpacked in
the same Chrome profile as a disposable signed-in Onshape Part Studio. Its
native host uses a per-user registration. No document URL, document ID, or
page content is forwarded to the desktop app.

| Check | Windows 11 development PC result |
| --- | --- |
| Chrome extension and native host | Passed: the exact Chrome extension ID was allowlisted in the local host, and the diagnostic pipe received active and inactive version-2 signals. |
| Onshape document versus inactive tab | Passed: a focused Part Studio produced an active signal; switching focus cleared it. The dashboard is excluded by the URL filter in automated tests. |
| Two Chrome windows | Passed in the updated source build at `c874ee4`: the physical LCD followed Onshape Drawing → Global → Drawing promptly when focus moved to an unrelated Chrome window and back. No mapped key leaked into the other window. The browser identity is tied to the focused window, not to `chrome.exe` alone. |
| Switching delay | The first two-heartbeat version felt slow. A short confirmation after tab/window changes made the LCD switch noticeably quicker in a live retest. |
| Numbered shortcut keys | In the December 18 preview.14 retest, Part Studio taps 1–5 started Create Sketch, Extrude, Revolve, Fillet, and Search tools once each. Holds 1–5 performed Undo, Redo, Copy, Paste, and Shortcut toolbar once each. The LCD labels/icons matched. Assembly key 1, 2, and 5 tap/hold pairs worked, as did key 4 hold. Key 3 tap/hold and key 4 tap remain inconclusive with only one object in the test assembly. |
| Dedicated base views | The user tested the configured view keys, including tap and hold, in the disposable Part Studio and reported that they work. The 90° roll keys are explicitly unassigned because [Onshape's published shortcuts](https://cad.onshape.com/help/Content/Home/keyboard_shortcuts_and_hotkeys.htm) do not provide the same camera roll. |
| Part Studio, Assembly, Drawing context | Preview.14 supplies editable manual pages for all three types. Selecting and saving Assembly keeps that page selected across Onshape tabs; it does not detect the tab type. Drawing key 1 tap opened Note, key 2 tap opened Dimension, and key 1 hold opened Diameter dimension; the other Drawing actions need a more conclusive test document. In the updated source build at `c874ee4`, the user saved Part Studio, Assembly, and Drawing in the Chrome extension popup. Switching Drawing → Assembly → Part Studio → Drawing restored each physical LCD page without a Global flash or stale page. These are user-saved labels, not automatic element-type detection. |
| Extension reload | Passed on the updated source build: reloading the unpacked extension while the disposable Drawing tab was open restored the Drawing LCD page within a few seconds, and numbered shortcuts continued to act once. |
| Desktop app restart | Passed after the atomic page-routing fix at `448f4f6`: restarting the development app restored Input/LCD Connected and the saved Drawing page without a duplicate shortcut action. |
| Rapid page and key routing | Passed after the same fix: switching Part Studio → Assembly → Drawing several times, then tapping numbered key 1 after each page settled, started Create Sketch, Insert, and Note once respectively. The LCD matched each page; no wrong-page action was observed. |
| Mouse-gesture motion experiment | Failed as a usable integration on Windows 11: a disposable Part Studio moved inconsistently, the ordinary pointer drifted, and the user observed an apparent click. The final 25-second diagnostic run recorded 459 cap frames, six synthetic drags, 50 pointer moves, and five wheel sends; those counts do not establish smooth camera navigation. Live injection is now disabled in source. |
| Six-axis Onshape motion | Not implemented. Preview.15 supplies button shortcuts only; preview.16 adds a limited, off-by-default keyboard fallback. Neither that fallback nor the rejected mouse-gesture experiment can provide continuous roll or simultaneous pan and rotation. |
| Pointer-free keyboard fallback | Implemented in source after preview.15, off by default and not included in that installer. Preview.16 includes the fallback, but its installed path has not been physically checked and the development extension and native host still require manual setup. A separate extension-popup opt-in, saved Part Studio/Assembly page, verified graphics-canvas click, fresh focus signal, and live foreground check are required before each bounded key step. In a disposable Part Studio, four pan directions, twist, forward/back tilt, and push/pull zoom moved the model; the user found it usable and reported the ordinary pointer stayed still without unintended clicks. Roll and simultaneous six-axis motion remain unavailable. Side tilt initially caused coupled pan; after the source fix, side tilt stayed still and intentional sideways pan still worked. The same pan, twist, tilt, and zoom controls worked cleanly in a disposable Assembly without pointer movement or tool activation. |
| Keyboard-focus safety | Passed in the same source test: an unrelated Chrome window received no cap action and showed Global; returning to Onshape did nothing until the model canvas was clicked again. Chrome's address bar and Onshape's Search tools text field remained unchanged while the cap moved. |
| Drawing motion boundary | Passed in the source test: with both keyboard experiment switches on, a saved Drawing page stayed visible and cap pan, twist, and zoom caused no Drawing action or typed character. |
| Keyboard fallback opt-out | Passed: after the user turned off the extension and desktop switches, cap motion stopped in Part Studio while its saved LCD page and numbered shortcut still worked. |
| Return to installed preview.15 | Passed: the source app exited, the pretest profile hash and previous Chrome native-host registration were restored, and the installed preview.15 app restarted. After the test host process was stopped, Chrome reconnected to the previous host. The saved Onshape page and numbered shortcuts returned without cap navigation. |
| Ordinary mouse responsiveness | During December 18 shortcut checks, the MX Master 3S pointer became intermittently jerky with the installed preview.14 app running; the waves stopped while OpenSPMouse was closed. A source build with `--diagnostic-no-display` still felt very laggy, so full-frame WinUSB output is not necessary to reproduce it. After a restart and moving the SpacePilot from the shared hub to a motherboard port, the mouse seemed smooth with both devices connected. Because both changes occurred together, the cause is unresolved; sustained use remains a release check. During the later source-build page-switch test, the user reported no waves of jerkiness so far. Moving the SpacePilot also required reconfiguring its LCD `MI_00` binding. |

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

## Onshape completion gate for full support

These checks are for a future full Onshape integration; they do not block
stable 1.0 for Fusion, MitCad, and SolidCraft. Record each physical result
with the browser version, Windows version, test document type, core commit,
and extension/native-host commit. The checks above remain partial evidence;
they do not establish complete navigation.

1. **Motion:** in a disposable Part Studio and Assembly, check each of six cap
   axes, mixed axes, dead zone, invert and speed controls, Dominant/Pan-Zoom/
   Rotation mode buttons, and smooth motion that stops at rest. Confirm the
   ordinary mouse remains usable. The source-only keyboard fallback passed
   initial pan, yaw, pitch, and zoom checks without pointer movement, while
   roll stayed inactive after its coupling fix. It chooses one axis at a time;
   full six-axis motion and sustained stability remain pending.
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
   fallback. The updated source build restores saved per-element pages across
   three document tabs and a second Chrome window. Rapid tab changes followed
   by key 1 also selected the matching tool. Part Studio's ten numbered
   actions, Assembly keys 1, 2, and 5 tap/hold plus key 4 hold, and the
   configured base view shortcuts have passed so far.
4. **Recovery and endurance:** restart the browser, extension, native host,
   desktop app, and USB device independently. Confirm each recovers without
   stale input or duplicate motion; leave a disposable document active for at
   least a minute of intermittent use. Extension reload and desktop app restart
   passed for the saved Drawing page. The previous native host recovered after
   the experiment was removed. Browser and USB restarts, plus sustained use of
   the keyboard fallback, remain pending for this integration.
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
