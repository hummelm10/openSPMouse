<picture>
  <source media="(prefers-color-scheme: dark)" srcset="assets/branding/openspmouse-logo-dark.svg">
  <img src="assets/branding/openspmouse-logo-light.svg" alt="OpenSPMouse" width="600">
</picture>

OpenSPMouse is an independently developed Windows companion for the SpacePilot Pro (USB `046D:C629`). It targets Windows 10 and 11 x64 and uses Windows HID for six-axis and button input. Its LCD transport uses WinUSB on the device's separate `MI_00` interface; no custom kernel driver is required.

The desktop app provides global and foreground-application profiles, axis sensitivity and direction controls, short- and long-press button actions, keyboard and mouse shortcuts, a read-only 3DxWare XML import preview, and a live 320×240 display preview. Its LCD applets include the function-key page, a picture slideshow using user-selected images, and a moving digital clock. It has native navigation bridges for SolidCraft and MitCad. The personal Autodesk Fusion add-in is maintained in a separate private repository and is excluded from this repository's history.

## Build and run

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0), then run:

```powershell
dotnet test OpenSPMouse.slnx -c Release
dotnet run --project src/OpenSPMouse.App/OpenSPMouse.App.csproj -c Release
```

To build the current Windows app installer, install [Inno Setup 6.3 or newer](https://jrsoftware.org/isdl.php) and run `.\packaging\build-installer.ps1`. It bundles the .NET runtime with the app. The LCD still needs the guided WinUSB step below; the [installer plan](docs/installer-plan.md) tracks the one-step clean-machine goal and its signed driver gate.

HID input works with the existing Windows HID binding on `MI_01`. To enable the LCD, follow [the guided WinUSB setup and rollback instructions](docs/winusb-setup.md). Bind **only** `USB\VID_046D&PID_C629&MI_00` to WinUSB. Stop 3DxWare while using OpenSPMouse so both programs do not act on the same input.

The desktop app checks every few seconds for `3DxService.exe`, `3dxnlserver.exe`, and Logitech `LCDMon.exe` and shows a warning when they are running. Stop them through Task Manager or Windows Services before navigating. Restarting Fusion can relaunch these legacy processes; check that the warning clears after Fusion starts. OpenSPMouse does not stop them automatically.

Profiles and LCD applet settings are stored in `%APPDATA%\OpenSPMouse\profiles.json` with a versioned schema. LCD brightness defaults to 100% and is saved there when changed with the GUI or the on-device Settings page. The XML importer reads the file you select, shows converted labels and supported actions, and flags actions requiring manual mapping. It does not modify the source XML or copy vendor artwork.

The Global LCD page gives the five numbered keys useful mouse actions in apps without specific mappings: left click, right click, middle click, wheel up, and wheel down. Holding those keys runs Undo, Redo, Copy, Paste, and Cut, respectively. Other app profiles inherit these until their own keys are mapped. The separate base rotation keys (HID 9 and 10) request 90° clockwise and counterclockwise view rolls in supported CAD integrations. The LCD header shows Dominant axis, Pan/Zoom, and Rotation on/off indicators in the same order as their physical buttons (HID 29, 28, and 27). Every mapping and icon can be edited.

New profiles include an Autodesk Fusion starter with editable motion settings and tool pages for its Design tabs. The Solid page begins with Create Sketch, Extrude, Revolve, Fillet, and Hole on taps; its five holds start Press Pull, Sweep, Loft, Chamfer, and Shell. Other Design tabs and Sketch also have their own held actions with smaller original LCD icons. Camera views stay on the dedicated base keys; Top, Front, and Right hold for Bottom, Back, and Left. The five physical function keys report separate held HID IDs 18–22, which run the corresponding key's held mapping. The base view keys use a 500 ms software hold. An upgrade adds missing starter pages and replaces only exact prior stock mappings, preserving user-edited or removed mappings, images, and brightness. Use **Add application…** to create a SolidCraft profile for its tested bridge.

The MitCad starter profile uses its local MCP bridge and has editable main and Sketch pages with five tap and five hold tools each. Its Sketch page follows MitCad's live sketch state, including command panels. The profile's mode banner explains when to turn MitCad's own 3D mouse input off or on; the dedicated MitCad profile controls that choice. The dedicated base views and two 90° roll keys animate through MitCad's camera pose stream, with fallback for older MCP capabilities. [MitCad verification](docs/mitcad-verification.md) records the remaining physical-device checks.

The Fusion profile also has a **Sketch** button page. While the private add-in reports an active sketch, function keys 13–17 become Line (`L`), Rectangle (`R`), Circle (`C`), Dimension (`D`), and Project (`P`). In **Buttons**, choose a named action such as **View · Isometric view** or **Fusion tool · Extrude**; the app fills the underlying command value. The editor previews tap and hold icons and offers **Restore default** beside each image. It can change every Fusion tab or Sketch mapping separately. Other app contexts use their normal app or Global mappings.

While the editor is in front, its selected profile and context drive both the LCD preview pane and physical LCD. Opening the editor from CAD initially selects that app's last active page. You can choose another page for inspection or use **Follow last active application** to resume automatic selection. Returning to the CAD window restores its live page and button actions.

The LCD bezel Menu opens the applet chooser; Up/Down choose and OK opens a page. Settings opens on-device brightness controls; Left/Right adjust the selected brightness. Picture Viewer and Clock leave CAD navigation and button mappings active. Choose a local picture folder and slideshow timing under **LCD preview → Picture Viewer and Clock settings**. Applying those settings rescans the folder; slides change with short random fade, wipe, or dissolve transitions. By default, the display opens Picture Viewer after five minutes without SpacePilot input, or Clock when no picture folder is configured. Cap motion or a numbered function key returns to the function page; the key still runs its mapped action. See the [applet controls and remaining hardware checks](docs/lcd-applets-plan.md).

## Application navigation

| Application | Local connection | Setup |
| --- | --- | --- |
| SolidCraft | Device-app TCP bridge on `127.0.0.1:8765` | Enable **Navigate with a device app** in SolidCraft. |
| MitCad | `mitcad-cli.exe mcp --connect` bridge by default; optional native device mode | Turn off MitCad's own 3D mouse input when using the starter MCP Bridge profile, so each movement and button runs once. Native mode gives MitCad sole control of motion and buttons; OpenSPMouse mappings are inactive and its LCD page is informational. Turn MitCad's device input back on for that mode. The CLI is found beside a running MitCad GUI, in standard install folders, or on `PATH`; `OPENSPMOUSE_MITCAD_CLI` can specify it directly. |
| Autodesk Fusion | Private loopback add-in on `127.0.0.1:39030` | Install the matching add-in from the private personal release. |
| Other applications | Keyboard/mouse button actions | Add a profile for the application's executable. Native six-axis navigation requires an application-specific adapter. |

The [architecture](docs/architecture.md) and [hardware notes](docs/hardware-protocol.md) document the independent implementation and current verification status.

For duplicate-free navigation, stop 3DxWare's direct application integration while OpenSPMouse is running. The desktop app also prevents a second OpenSPMouse instance from starting in the same Windows session.

## License

Code is GPL-3.0-only. See [LICENSE](LICENSE). Original branding assets are dedicated under CC0-1.0 as described in [assets/branding](assets/branding/README.md). This repository includes no 3Dconnexion, Logitech, or Autodesk software, firmware, artwork, or SDK code.
