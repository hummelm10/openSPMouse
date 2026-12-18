# Architecture and provenance

OpenSPMouse is an independent implementation for the SpacePilot Pro USB device
(`046D:C629`) on Windows 10/11 x64. The device is composite: interface `MI_01`
provides HID multi-axis and button reports; interface `MI_00` provides the
320×240 color display and its controls. The user-mode application reads the
Windows HID stack and uses the Microsoft WinUSB driver for `MI_00`. No custom
kernel driver is distributed.

The implementation is based on observed device behavior, public platform APIs,
and original code. The repository contains no 3Dconnexion or Logitech binary,
source, SDK header, profile default, image, or icon. Public protocol notes can
inform experiments; independently captured fixtures and tests are the authority
for this device. Local raw captures and a user's 3DxWare XML files belong under
ignored `captures/raw/` or `local-data/`, never in commits.

The GPL-3.0-only core lives in this repository. The Autodesk Fusion add-in lives
in the separate `openSPMouse-fusion` repository, checked out at ignored
`fusion-private/`. The add-in is GPL-3.0-only with a narrow Fusion linking
exception. Core and Fusion have separate prerelease installers; combined builds
are local-only. The add-in is intended for public distribution as original
code using documented Fusion API calls and identifiers. Copied Autodesk
source, artwork, and other vendor materials are excluded.

## Application routing

Application integrations are explicit. SolidCraft uses its device-app
navigation bridge; MitCad uses its local `mcp --connect` interface; Autodesk
Fusion uses the original separate add-in. Generic profiles provide button
shortcuts, not universal six-axis CAD navigation. The foreground executable or
verified browser tab selects the active profile. A per-app page can then follow
the CAD application's context when that integration provides one.

Onshape is experimental. Its unpacked browser extension and native host send
only verified tab identity and a user-saved Part Studio, Assembly, or Drawing
page; the current installer does not set up the extension. An opt-in keyboard
fallback included in preview.16 can move one supported axis at a time, without
roll. A separate private research repository contains an offline same-user
motion pipe receiver and TLS mock. The core's matching pipe sender is dormant
unless explicitly launched with `--research-onshape-native-ipc`. Neither pipe end
implements Onshape's browser protocol or ships as a navigation service. See the
[Onshape feasibility](onshape-feasibility.md) and
[native research plan](onshape-native-bridge-plan.md).

## LCD display ownership

`OpenSPMouse.Core.Display.LcdAppletController` owns only the display mode and
bezel navigation. It receives monotonic time and device events; it never reads
the foreground application, sends CAD motion, opens files, or writes USB
frames. `ProfileDocument.LcdApplets` persists display preferences separately
from per-application motion and button mappings.

`LcdPreviewRenderer` draws function-key mappings; `LcdAppletRenderer` draws the
chooser, Picture Viewer, and Clock. `PictureLibrary` scans the user's chosen
folder and decodes one bounded, frozen image off the WPF UI thread. All
renderers return the same preview/RGB565 frame shape. `MainWindow` selects one
frame in `RefreshDisplayAsync`, then uses the existing generation check and
serialized WinUSB writer. Reconnect resends the current mode without changing
it. Foreground changes still update the function page behind an applet, so a
future browser profile can share these LCD modes.

Sources: [Microsoft composite USB device enumeration](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/enumeration-of-the-composite-parent-device), [Windows HID collections](https://learn.microsoft.com/en-us/windows-hardware/drivers/hid/finding-and-opening-a-hid-collection), [WinUSB](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/windows-desktop-app-for-a-usb-device), [SpacePilot Pro protocol observations](https://github.com/MiguelDLM/3dxdisp-pro), [SolidCraft navigation bridge](https://github.com/tangency-labs/solidcraft/blob/main/docs/3d-mouse.md), [MitCad MCP](https://github.com/mitcad/Mitcad/blob/main/docs/mcp.md), [Fusion viewport API](https://help.autodesk.com/cloudhelp/ENU/Fusion-360-API/files/core_Viewport_camera.htm).

