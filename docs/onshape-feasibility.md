# Onshape integration path

Onshape is the current integration candidate after the Fusion, LCD applet,
MitCad, and SolidCraft implementations. SolidCraft's remaining physical checks
are deferred to the final release pass; they have not been recorded as passed.
Onshape runs in a browser, so the foreground `chrome.exe` or `msedge.exe` alone
cannot identify an Onshape document among unrelated tabs or windows.

## Available interfaces

Onshape [supports 3Dconnexion devices](https://cad.onshape.com/help/Content/Plans/my_account_preferences.htm)
and [documents keyboard and mouse navigation](https://cad.onshape.com/help/Content/View/view_navigation_and_the_view_cube.htm).
Its public [element-tab extension messages](https://onshape-public.github.io/docs/app-dev/messages/element-tab/)
can request camera properties, but the reviewed messages do not expose a setter
for continuous viewport motion. Onshape's documented arrow, pan, and zoom
shortcuts could provide a pointer-free limited-navigation prototype. They do
not supply camera roll, proportional speed, or simultaneous six-axis motion.

The existing browser navigation path uses a local 3Dconnexion service:
[3Dconnexion lists `3DxNLServer` as a driver component](https://3dconnexion.com/uk/support/faq/which-components-are-included-in-the-driver/).
[3Dconnexion's Onshape troubleshooting guide](https://3dconnexion.com/cl/support/faq/no-navigation-in-onshape/)
names `3DxNLServer` and `127.51.68.120:8181`, and its
[certificate note](https://3dconnexion.com/uk/support/faq/certification-practice-statement/)
describes the local TLS connection. Independent GPL Linux projects
([example one](https://github.com/Pace17881/spnav-onshape-bridge),
[example two](https://github.com/marionuevo/onshape-spacemouse-bridge))
report navigation by implementing that browser protocol. They establish a
possible research path, not a stable Onshape API or a tested Windows adapter.
OpenSPMouse must document its own observations and implement its own code; no
vendor SDK, driver code, or third-party bridge implementation is copied here.
The [current Onshape terms](https://www.onshape.com/en/legal/terms-of-use)
restrict reverse engineering and apply additional API conditions to access
outside the unmodified client. Independent implementations do not establish
permission to clone or distribute that protocol. Onshape's public
[element-tab messages](https://onshape-public.github.io/docs/app-dev/messages/element-tab/)
and an [Onshape staff answer](https://forum.onshape.com/discussion/23047/send-control-input-to-onshape-using-the-api)
do not identify a supported continuous camera setter.
[Onshape's App Store FAQ](https://cad.onshape.com/help/Content/Home/app_store_faqs.htm)
directs API integration questions to its Partner Development team. The
[inquiry draft](onshape-integration-inquiry.md) is prepared but unsent.

## Development sequence and current result

1. **Identify the active site — implemented in source.** A versioned
   website-origin profile match activates only when a trusted browser signal
   says the foreground tab is `https://cad.onshape.com`. The extension uses a
   [narrow host permission](https://developer.chrome.com/docs/extensions/reference/api/tabs)
   and [native messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging)
   to report its active tab. The desktop listener checks the actual foreground
   browser, expires stale reports, and falls back to the ordinary executable
   or Global profile on disconnect. It does not infer the site from a browser
   executable or title alone.
2. **Add editable shortcuts — implemented, partly verified.** The
   button/LCD profile has Part Studio, Assembly, and Drawing pages built from
   documented shortcuts. Picture Viewer and Clock remain independent of
   foreground identity. All ten Part Studio numbered actions passed a
   disposable document check. Assembly is mostly checked; its mate visibility
   and snap controls need a richer test assembly. The Drawing page and Note
   passed; several other Drawing actions need a more conclusive drawing.
   The prototype extension now lets a user save a page type for each Onshape
   document element. The element IDs stay in browser storage, and only the
   selected page name reaches OpenSPMouse. The saved-page handoff passed
   automated tests and live switching across Part Studio, Assembly, and
   Drawing, another Chrome window, an extension reload, and desktop restart.
   The private preview.15 core installer has these changes, while the extension
   and native host are still manually installed experiments.
3. **Prototype six-axis navigation separately — rejected for live use.** A
   source-only experiment translated cap motion into Onshape's [documented
   mouse navigation](https://cad.onshape.com/help/Content/View/view_navigation_and_the_view_cube.htm)
   in a disposable Part Studio. The live test moved inconsistently, displaced
   the ordinary pointer, and produced an apparent click. Mouse gestures also
   cannot provide simultaneous pan and rotation or continuous roll. Live
   injection is disabled, and the experiment is excluded from installers. The
   existing 3Dconnexion local-service protocol is a research lead, not an
   approved extension point. Keep any protocol research and original service
   implementation isolated in a private repository and review the applicable
   terms before distribution. The [native bridge plan](onshape-native-bridge-plan.md)
   records the architecture and safety gates. The unsent
   [Onshape inquiry draft](onshape-integration-inquiry.md) asks for a sanctioned
   continuous camera path and distribution guidance. An opt-in pointer-free
   keyboard fallback is now included in preview.16, with a
   graphics-focus guard and one bounded axis at a time. Automated tests and
   an initial physical Part Studio/Assembly check passed: pan, yaw, pitch, and
   zoom worked without moving the ordinary pointer. Roll stays inactive, and
   the focus guard stopped motion in other windows and text fields. It still
   cannot satisfy the full six-axis requirement or claim sustained navigation.
4. **Validate before claiming support.** Test all axes, mixed motion, rest,
   buttons, Onshape document and tab changes, two browser windows, Chrome and
   Edge, browser restart, device reconnect, and sustained navigation. Check
   that only the foreground Onshape tab moves and that an ordinary browser tab
   gets the Global profile. Review the
   [applicable Onshape terms](https://www.onshape.com/en/legal/terms-of-use)
   and API conditions before distributing any motion integration.

Onshape is experimental and does not block stable 1.0 for Fusion, MitCad, and
SolidCraft. Its own six-axis gate remains open: preview.15 supplies
browser-aware button shortcuts, and preview.16 adds a limited, off-by-default
keyboard fallback. The extension and native host still require manual setup,
and the installed preview.16 path needs testing. A source-build physical
SpacePilot Pro check found that fallback usable for pan, yaw, pitch, and zoom,
but it has no roll or simultaneous six-axis control. A permitted continuous
camera path, sustained use, and the remaining integration checks are required
before Onshape can be called complete.

The website profile model and editable [Onshape starter shortcuts](../src/OpenSPMouse.Core/Profiles/OnshapeDefaults.cs)
are implemented in source. The [browser identity prototype](../experiments/onshape-browser/README.md)
and desktop listener passed an initial Chrome 159, two-window physical LCD
check on Windows 11; see the [verification log](onshape-verification.md).
The browser cannot infer whether an element is a Part Studio, Assembly, or
Drawing from the currently used public signal. The documented [elements API](https://onshape-public.github.io/docs/api-adv/documents/)
can return an element type, but a desktop API client would require
[authentication](https://onshape-public.github.io/docs/auth/) and an explicit
change to the current no-document-ID browser signal. Do not infer type from
undocumented page internals. The source build supplies editable Part Studio,
Assembly, and Drawing shortcut pages from [Onshape's published keyboard
shortcuts](https://cad.onshape.com/help/Content/Home/keyboard_shortcuts_and_hotkeys.htm).
The user can label each element once in the extension popup; the saved page
then follows tab switches. The Buttons editor supplies the fallback page for
unlabeled elements. This is a saved user choice, not automatic type detection.
