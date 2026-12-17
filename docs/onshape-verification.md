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
| Numbered shortcut keys | Passed for numbered key 1 tap (Create Sketch) and key 5 hold (Shortcut toolbar), once each with matching LCD labels. Other tap/hold pairs remain unverified. |
| Dedicated base views | The user tested the configured view keys, including tap and hold, in the disposable Part Studio and reported that they work. The 90° roll keys are explicitly unassigned because [Onshape's published shortcuts](https://cad.onshape.com/help/Content/Home/keyboard_shortcuts_and_hotkeys.htm) do not provide the same camera roll. |
| Part Studio, Assembly, Drawing context | Not yet detected. The experimental tool defaults target a Part Studio. |
| Six-axis Onshape motion | Not implemented. The site profile supplies button shortcuts only. |

Before offering Onshape support in an installer, test each tap and hold action,
view shortcut, Chrome/Edge restart, multiple profiles and windows, device
reconnect, and sustained use. Then prototype and verify continuous six-axis
navigation separately and review the distribution terms. Chrome's normal
Windows extension distribution requires a Chrome Web Store listing; see the
[optional installer plan](installer-plan.md#optional-onshape-browser-support).
