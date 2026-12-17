# Onshape integration path

Onshape is the next application candidate after the current Fusion, LCD applet,
MitCad, and SolidCraft implementations. SolidCraft's remaining physical checks
are deferred to the final release pass; they have not been recorded as passed.
Onshape runs in a browser, so the foreground `chrome.exe` or `msedge.exe` alone
cannot identify an Onshape document among unrelated tabs or windows.

## Available interfaces

Onshape [supports 3Dconnexion devices](https://cad.onshape.com/help/Content/Plans/my_account_preferences.htm)
and [documents keyboard and mouse navigation](https://cad.onshape.com/help/Content/View/view_navigation_and_the_view_cube.htm).
Its public [element-tab extension messages](https://onshape-public.github.io/docs/app-dev/messages/element-tab/)
can request camera properties, but the reviewed messages do not expose a setter
for continuous viewport motion. Shortcut mappings are possible, but mouse or
keyboard emulation has not been shown to provide simultaneous six-axis motion.

The existing browser navigation path uses a local 3Dconnexion service:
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

## Development sequence

1. **Identify the active site.** Add a versioned website-origin profile match
   that is used only when a trusted browser signal says the foreground tab is
   `https://cad.onshape.com`. A Chrome/Edge extension can use a
   [narrow host permission](https://developer.chrome.com/docs/extensions/reference/api/tabs)
   and [native messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging)
   to report its active tab. Match the actual foreground browser, expire stale
   reports, and fall back to the ordinary executable or Global profile on
   disconnect. Do not infer the site from a browser executable or title alone.
2. **Add editable shortcuts.** Once tab identity is reliable, seed an Onshape
   button/LCD profile from its documented shortcuts and check each action in a
   disposable document. Keep the selected Picture Viewer or Clock independent
   of foreground identity. The site profile must not claim native six-axis
   navigation before a motion adapter passes live tests.
3. **Prototype six-axis navigation separately.** First test whether
   user-driven cap motion can be translated into Onshape's [documented mouse
   navigation](https://cad.onshape.com/help/Content/View/view_navigation_and_the_view_cube.htm)
   in a disposable Part Studio. Keep this source-only, require the exact
   foreground Onshape tab, stop motion on lost focus or stale input, and check
   how it interacts with the ordinary mouse. Mouse gestures may not provide
   simultaneous six-axis movement; measure that limitation before integrating
   the experiment. The existing 3Dconnexion local-service protocol is a
   research lead, not an approved extension point. Do not capture or implement
   that internal protocol without an authorization and terms review.
4. **Validate before claiming support.** Test all axes, mixed motion, rest,
   buttons, Onshape document and tab changes, two browser windows, Chrome and
   Edge, browser restart, device reconnect, and sustained navigation. Check
   that only the foreground Onshape tab moves and that an ordinary browser tab
   gets the Global profile. Review the
   [applicable Onshape terms](https://www.onshape.com/en/legal/terms-of-use)
   and API conditions before distributing any motion integration.

This work does not change the v1 release gate for the three named desktop CAD
applications. Onshape remains an experimental candidate until a live browser
and physical SpacePilot Pro test demonstrates stable, duplicate-free motion.

The website profile model and editable [Onshape Part Studio starter shortcuts](../src/OpenSPMouse.Core/Profiles/OnshapeDefaults.cs)
are implemented in source. The [browser identity prototype](../experiments/onshape-browser/README.md)
and desktop listener passed an initial Chrome 159, two-window physical LCD
check on Windows 11; see the [verification log](onshape-verification.md).
The signal does not yet identify whether the selected Onshape element is a Part
Studio, Assembly, or Drawing. The documented [elements API](https://onshape-public.github.io/docs/api-adv/documents/)
can return an element type, but a desktop API client would require
[authentication](https://onshape-public.github.io/docs/auth/) and an explicit
change to the current no-document-ID browser signal. Do not infer type from
undocumented page internals. The source build supplies editable Part Studio,
Assembly, and Drawing shortcut pages from [Onshape's published keyboard
shortcuts](https://cad.onshape.com/help/Content/Home/keyboard_shortcuts_and_hotkeys.htm).
The user selects the page in the Buttons editor; this selection drives the
live LCD and numbered keys and persists in the profile. Automatic routing
needs a separate opt-in design.
