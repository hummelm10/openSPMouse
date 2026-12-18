<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/branding/openspmouse-logo-dark.svg">
  <img src="assets/branding/openspmouse-logo-light.svg" alt="OpenSPMouse" width="600">
</picture>

OpenSPMouse is an independently developed Windows companion for the SpacePilot Pro (USB `046D:C629`). It targets Windows 10 and 11 x64 and uses Windows HID for six-axis and button input. Its LCD transport uses WinUSB on the device's separate `MI_00` interface; no custom kernel driver is required.

The desktop app provides global and foreground-application profiles, axis
sensitivity and direction controls, short- and long-press button actions,
keyboard and mouse shortcuts, a read-only 3DxWare XML import preview, and a
live 320×240 display preview. Its LCD applets include the function-key page, a
picture slideshow using user-selected images, and a moving digital clock.

SolidCraft and MitCad use native navigation bridges. The Autodesk Fusion
add-in is maintained in a separate private repository and is excluded from
this repository's history.

The stable 1.0 target is six-axis navigation in Fusion, MitCad, and SolidCraft, plus the core profiles and LCD features. Onshape remains an experimental shortcut integration; its current browser setup is not included in the installer and full six-axis navigation is still research.

Find setup, CAD verification, architecture, and contributor guides in the
[documentation index](docs/README.md).

## Install the preview

For a first run:

1. Download and run the published [preview.16 Windows installer](https://github.com/hummelm10/openSPMouse/releases/tag/v0.1.0-preview.16). It includes the .NET runtime and stock profiles, even if a CAD program is not installed. Its installed-device check is still pending.
2. Connect the SpacePilot Pro and complete the guided LCD setup during installation. The installer explains that it configures **only** the display interface (`MI_00`); motion and buttons remain on Windows HID (`MI_01`).
3. Open OpenSPMouse and check that **Input** and **LCD** both show **Connected**. The physical LCD should open on **LCD APPS**; choose Function Keys to see the current profile.

A fresh install offers Windows sign-in and direct-to-tray choices, both off by
default. Upgrades keep saved choices. See the [separate-installer test
checklist](docs/installer-test-checklist.md) for clean-install checks and the
[user guide](docs/user-guide.md) for profiles, applets, and screenshots.

Windows 10 x64 compatibility remains a target, but a physical Windows 10 test is still pending. [Microsoft's current .NET 10 support list](https://learn.microsoft.com/en-us/dotnet/core/install/windows#supported-versions) limits Windows 10 support to LTSC and Enterprise editions.

For Fusion, close Fusion and install the [separate Fusion add-in preview](https://github.com/hummelm10/openSPMouse-fusion/releases/tag/fusion-v0.1.0-preview.5)
from its private repository. The core installer has Fusion mappings but no
add-in files. It warns when those files are missing. If they are installed, it
warns about a disconnected add-in only while Fusion is running. The combined
core/Fusion bundle is for local testing and is not a GitHub release.

Release links follow each repository's visibility. The Fusion add-in repository
is currently private and requires access.

## Build and run

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), then run:

```powershell
dotnet test OpenSPMouse.slnx -c Release
dotnet run --project src/OpenSPMouse.App/OpenSPMouse.App.csproj -c Release
```

To build the Windows app installer, install [Inno Setup 6.3 or
newer](https://jrsoftware.org/isdl.php) and run
`.\packaging\build-installer.ps1 -Version 0.1.0-preview.16`, replacing the
example version with the intended release version. It bundles the .NET runtime
and the exact-device inbox WinUSB setup helper.

The [installer plan](docs/installer-plan.md) tracks verification gates and the
signed-driver fallback if inbox selection fails on supported systems. This
core-only installer includes the editable Fusion profile and reports missing
files or a running but disconnected add-in.

HID input works with the existing Windows HID binding on `MI_01`. To enable
the LCD when running from source, follow [the automatic WinUSB setup and
rollback instructions](docs/winusb-setup.md). Bind **only**
`USB\VID_046D&PID_C629&MI_00` to WinUSB. Stop 3DxWare while using
OpenSPMouse so both programs do not act on the same input.

For legacy-software warnings, profiles, application pages, LCD applets, and screenshots, see the [user guide](docs/user-guide.md).

## Application navigation

| Application | Local connection | Setup |
| --- | --- | --- |
| SolidCraft | Device-app motion bridge on `127.0.0.1:8765` and authenticated local tool/context channel | Enable **Navigate with the 3D mouse** and **Navigate with a device app** under 3D mouse settings, plus **Assistant → Agents through MCP → Let AI agents connect** for tools and pages. Apply the SolidCraft settings. See [SolidCraft setup and verification](docs/solidcraft-verification.md). |
| MitCad | `mitcad-cli.exe mcp --connect` bridge by default; optional native device mode | Turn off MitCad's own 3D mouse input when using the starter MCP Bridge profile, so each movement and button runs once. Native mode gives MitCad sole control of motion and buttons; OpenSPMouse mappings are inactive and its LCD page is informational. Turn MitCad's device input back on for that mode. The CLI is found beside a running MitCad GUI, in standard install folders, or on `PATH`; `OPENSPMOUSE_MITCAD_CLI` can specify it directly. |
| Autodesk Fusion | Private loopback add-in on `127.0.0.1:39030` | Install the separate Fusion add-in from its private release. The core app retains its Fusion profile when the add-in is absent. |
| Onshape (experimental) | Verified active-document signal from an optional Chrome/Edge extension and native host | The installer includes editable Part Studio, Assembly, and Drawing shortcut pages and an off-by-default, limited keyboard cap fallback for Part Studio and Assembly. The [browser bridge source](experiments/onshape-browser/README.md) must still be installed manually; it is not set up by the installer. The fallback has no roll or simultaneous axes. Full six-axis Onshape navigation is still a [research task](docs/onshape-feasibility.md). |
| Other applications | Keyboard/mouse button actions | Add a profile for the application's executable. Native six-axis navigation requires an application-specific adapter. |

The [architecture](docs/architecture.md) and [hardware notes](docs/hardware-protocol.md) document the independent implementation and current verification status. The [adapter development guide](docs/adapter-development.md) explains how to add another application's native navigation and tool pages.

For duplicate-free navigation, stop 3DxWare's direct application integration while OpenSPMouse is running. The desktop app also prevents a second OpenSPMouse instance from starting in the same Windows session.

## License

Code is GPL-3.0-only. See [LICENSE](LICENSE). Original branding assets are dedicated under CC0-1.0 as described in [assets/branding](assets/branding/README.md). This repository includes no 3Dconnexion, Logitech, or Autodesk software, firmware, artwork, or SDK code.
