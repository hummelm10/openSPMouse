# OpenSPMouse user guide

OpenSPMouse provides six-axis input, programmable buttons, and a 320×240 LCD page for the SpacePilot Pro on Windows 10 or 11 x64. This LCD screenshot shows the stock MitCad Surface page rendered by the app with original tap and hold icons.

For installation and developer topics, see the [documentation index](README.md).

![MitCad Surface LCD page with five tap actions, five hold actions, and mode indicators](images/mitcad-surface-lcd.png)

## Install and connect

1. Install the current OpenSPMouse Windows build, or [build it from source](../README.md#build-and-run). Plug in the SpacePilot Pro.
2. The cap and buttons use the Windows HID input interface (`MI_01`). The interactive installer configures the LCD before Finish. If the app later shows **LCD: Unavailable** after you change USB ports, click **Set up LCD** in its status bar or use the Start menu's **Configure SpacePilot Pro LCD** shortcut. The [guided WinUSB setup](winusb-setup.md) targets only the display interface (`MI_00`), with a manual fallback if Windows rejects the inbox driver.
3. Open the app and check that **Input** and **LCD** both say **Connected**. If a warning names 3DxWare or Logitech LCD Manager, stop that legacy software before navigating so two programs do not handle the same device.

The LCD page should appear after connection and recover after a USB reconnect. [Setup and rollback](setup.md) covers driver checks and restoration.

Every few seconds, the desktop app checks for `3DxService.exe`, `3dxnlserver.exe`, and Logitech `LCDMon.exe`. It warns while any are running; it does not stop them automatically. Stop them through Task Manager or Windows Services before navigating. Restarting Fusion can relaunch them, so check that the warning clears after Fusion starts.

## Profiles and mappings

**Global** applies when the foreground application has no named profile. Its five numbered keys tap for left, right, and middle click, then wheel up and down. Holding them runs Undo, Redo, Copy, Paste, and Cut. A named application profile can override these actions; unmapped keys inherit the Global mapping.
Global cannot be removed from the profile list. If an older profile file omits it,
OpenSPMouse restores the stock Global profile while keeping the other profiles.

The separate base rotation keys (HID 9 and 10) request 90° clockwise and counterclockwise view rolls in supported CAD integrations. The LCD header shows Dominant axis, Pan/Zoom, and Rotation on/off indicators in the same top-to-bottom order as their physical buttons (HID 29, 28, and 27). Every mapping and icon is editable.

Select a profile in the left pane to edit it. **Add application…** lists running windows with their `.exe` names and folders, lets you browse to an `.exe`, or accepts a bare name such as `FutureCad.exe` for a program you have not installed yet. Give the profile a readable name. A selected full path applies to that copy of the app; a bare `.exe` name matches that name wherever it is installed. The stock Fusion, MitCad, and SolidCraft profiles are available and editable even when those CAD programs are absent; an absent program simply cannot become the active foreground profile. In **Motion**, adjust dead zone, sensitivity, direction, dominant-axis mode, pan/zoom, and rotation. In **Buttons**, select a physical key and mapping context, then choose a named short-press or hold action. For example, **View · Isometric view** and **Fusion · Solid · Extrude** fill in the underlying app command for you. App and page names distinguish similar tools, such as Surface Extrude and Model Extrude. The icon previews show what will appear on the LCD. **Restore default** restores the bundled icon for that profile, context, and key; it does not recover an earlier custom image. Click **Save profiles** after editing.

The active application and supported app contexts change automatically when focus moves between windows. While the editor is in front, its selected profile and context drive both the preview pane and physical LCD. Opening the editor from CAD initially selects that app's last active page. You can select another page for inspection or use **Follow last active application** to resume automatic selection. **Show selected page on device** sends that page to the physical LCD. Returning to the CAD window restores its live page and button actions; other app contexts use their own mappings or inherit Global. Onshape's document-tab type is selected manually for now, as described below.

### Autodesk Fusion starter

New profiles include an Autodesk Fusion starter with editable motion settings and tool pages for its Design tabs. The Solid page taps start Create Sketch, Extrude, Revolve, Fillet, and Hole; its holds start Press Pull, Sweep, Loft, Chamfer, and Shell. Other Design tabs and Sketch have their own held actions and smaller original icons. Camera views remain on the dedicated base keys: holding Top, Front, and Right selects Bottom, Back, and Left. The five numbered physical keys report distinct held HID IDs 18–22, which run their corresponding held mappings; base view keys use a 500 ms software hold.

The core-only installer includes these Fusion mappings but no private add-in files. When the Fusion profile is selected or Fusion is in front, a banner distinguishes missing add-in files, an incomplete standard-folder copy, and files present but disconnected. A custom add-in location can work even when no files appear in the standard folders; a live connection clears the banner. Install the matching private Fusion add-in to enable its six-axis navigation and tool commands.

The private Fusion add-in reports an active sketch. Then function keys 13–17 tap for Line (`L`), Rectangle (`R`), Circle (`C`), Dimension (`D`), and Project (`P`). You can edit mappings separately on every Fusion tab or Sketch page. When an existing profile is upgraded, missing starter pages are added and only exact prior stock mappings are replaced. Edited or removed mappings, custom images, and brightness are preserved.

### MitCad device ownership

The MitCad starter has editable Solid, Surface, Sheet Parts, Assembly, Build, Manage, and Sketch pages, each with five tap and five hold actions and original icons. Solid inherits the earlier main-page mappings. Sketch takes priority during editing, including command panels. The bridge reads the selected ribbon tab through Windows UI Automation without changing tabs; this was tested with MitCad 0.89.0 on Windows 11. Later MitCad versions may need a compatibility check. The schema 12/13 migrations add these pages while preserving customized mappings and icons.

The profile offers two navigation modes in **Motion**; its mode banner explains when to turn MitCad's own device input off or on:

- **OpenSPMouse MCP bridge:** Turn **off** MitCad's own 3D mouse device input in MitCad Preferences. OpenSPMouse then owns cap motion and buttons, including its animated view mappings. The bridge connects through MitCad's local `mitcad-cli.exe mcp --connect` interface. The Sketch page follows MitCad's active sketch; supported design-tab pages follow its ribbon selection.
- **MitCad native input:** Turn MitCad's own 3D mouse device input **on**. MitCad owns motion and buttons, and OpenSPMouse's button mappings are inactive for that app. Native assignments are configured in MitCad.

Use one mode at a time to avoid duplicate movement or button actions. The mode is saved in the MitCad profile. Dedicated base views and both 90° roll keys animate through MitCad's camera pose stream, with fallback for older MCP capabilities. For connection details, see [application navigation](../README.md#application-navigation); [MitCad verification](mitcad-verification.md) records the completed Windows 11 checks and outstanding cross-version checks.

### SolidCraft starter

SolidCraft has three relevant switches. In **Preferences → Input → 3D mouse**, turn on **Navigate with the 3D mouse** (the master navigation switch) and **Navigate with a device app on this computer** (the OpenSPMouse motion bridge). In **Preferences → Assistant → Agents through MCP**, turn on **Let AI agents connect** for tool commands and tab-aware LCD pages. Click **Apply** or **OK** to keep the changes. The two connections use different ports and roles; the latter is SolidCraft's authenticated control channel, and no separate MCP client is required. If the device-app bridge is connected but the master switch is off, the cap still will not move the view. If only the motion channel is connected, numbered SolidCraft tool mappings and automatic tab pages are unavailable. See [SolidCraft setup](solidcraft-verification.md#connect-both-local-channels) for connection details.

The starter profile has editable Model, Surface, Assemble, Insert, Inspect, Annotate, Manage, View, Sheet Metal, Weldments, and Sketch pages, each with five tap and hold actions and original icons. Sketch takes priority while editing. The dedicated base views and two 90° roll keys use smooth fitted camera commands when the control channel is present. The [SolidCraft verification checklist](solidcraft-verification.md#physical-completion-checks) tracks completed checks and the remaining checks for the newer pages.

### Onshape experimental pages

The core installer includes an Onshape website profile with editable Part Studio, Assembly, and Drawing shortcut pages. The separate browser extension and native host remain development-only and are **not** installed by the core installer. When configured, their active-tab signal distinguishes an Onshape document from another Chrome window without sending document IDs or page contents to the desktop app. In the source extension, click its icon on each Onshape document tab and save **Part Studio**, **Assembly**, or **Drawing** once. The extension keeps that choice in Chrome and sends only the page name to OpenSPMouse, so the LCD and numbered keys follow the tab. An unlabeled tab uses the profile's **Buttons → Mapping page** choice. The main Part Studio page keeps existing personal mappings when new pages are added. The Onshape profile banner shows whether shortcuts are active, waiting for a focused document, or need the browser bridge.

The five Assembly taps are Insert, Fasten mate, Show mates, Snap mode, and Undo; their holds are Search tools, Mate connector, Show mates mode, Shortcut toolbar, and Redo. The Drawing taps are Note, Dimension, Projected view, Previous sheet, and Next sheet; their holds are Diameter dimension, Radial dimension, Update views, First sheet, and Last sheet. The shortcuts come from [Onshape's keyboard-shortcut guide](https://cad.onshape.com/help/Content/Home/keyboard_shortcuts_and_hotkeys.htm) and [Drawing Dimension help](https://cad.onshape.com/help/Content/Drawing/drawing_-_dimension.htm). The Drawing page disables the dedicated 3D view keys so they do not send Part Studio shortcuts into a drawing. Onshape's shortcuts can be customized in Onshape; update the matching OpenSPMouse action if yours differ. Preview.15 provides no Onshape cap navigation. A source-only, opt-in keyboard fallback is being tested, but cannot provide roll or simultaneous six-axis motion. The failed mouse-gesture experiment remains disabled.

## LCD applets

On each full OpenSPMouse launch, the LCD starts on **LCD APPS**. The device's **Menu** bezel key opens this chooser again later. Use the pad's **Up/Down** arrows to select Function Keys, Picture Viewer, or Clock, then press **OK**. **Back** returns to the function-key page. If left untouched, the chooser gives way to the configured idle Picture Viewer or Clock. Reconnecting the USB device while OpenSPMouse is running restores the page already selected. **Settings** opens the on-device settings page; select Brightness and use **Left/Right** to adjust it. Brightness defaults to 100% and is saved when changed here or with the GUI buttons.

![LCD applet chooser](images/chooser.png)

In the desktop **LCD preview** tab, expand **Picture Viewer and Clock settings**. Choose a local picture folder, slide interval, shuffle and fill options, clock format, and the idle delay. Click **Apply LCD settings** to save and rescan the folder after adding pictures. Slides use short random fade, wipe, or dissolve transitions. The clock can show local time and date, and its image shifts to reduce static display content. Picture Viewer and Clock leave CAD navigation and button mappings active. By default, the LCD opens Picture Viewer after five minutes without SpacePilot input, or Clock if no picture folder is configured. Cap motion or a numbered function key returns from an idle applet to the function-key page; the key still performs its mapped action. See [applet controls and remaining hardware checks](lcd-applets-plan.md).

If the desktop status reads **LCD: Unavailable**, click **Set up LCD** beside it to open the installed setup guide. The input HID child remains separate from the LCD child.

| Settings page | Clock page |
| --- | --- |
| ![LCD brightness settings](images/settings.png) | ![LCD clock](images/clock.png) |

## Launch preferences

On a fresh install, the installer offers separate choices for starting OpenSPMouse when you sign in to Windows and starting directly in the system tray without opening a desktop window. Both are off by default. Upgrades or reinstalls that keep your profile preserve the saved choices. You can change either later in **App settings**. Double-click the tray icon to open the window; right-click it and choose **Exit** before uninstalling. The sign-in option writes a per-user Windows startup entry, which the uninstaller removes. If tray creation fails, the app opens its window so the controls remain available.

Closing the desktop window hides OpenSPMouse in the tray and leaves its current LCD page running. Choosing **Exit** from the tray ends the app and draws a subdued **Stopped** frame with the project mark on the LCD. If the display is disconnected or its final USB write fails, the previous image may remain until the next connection or power cycle.

![OpenSPMouse project mark above the Stopped message on the LCD after Exit](images/stopped.png)

## Back up and restore settings

The app stores profiles, LCD applet preferences, brightness, and launch preferences in `%APPDATA%\OpenSPMouse\profiles.json` using a versioned schema. To back up your configuration, close OpenSPMouse and copy that file to a private location outside the source repositories. To restore it, close the app, replace the file with your backup, then reopen OpenSPMouse. Keep a copy of the current file before replacing it.

**Import 3DxWare XML…** reads the legacy file you select and previews converted labels, supported actions, and actions needing manual mapping before conversion. The source XML is not changed, and vendor artwork is not copied. Back up any legacy XML separately; do not put personal XML or vendor images in this repository. For LCD driver rollback, follow the [WinUSB restore steps](winusb-setup.md#restore-the-display-binding).

Packaged builds check the core GitHub repository's latest stable release after startup. If a newer version is available, OpenSPMouse offers its release page so you can choose the installer. While the repository is private or unavailable, no update prompt appears. The app does not download or install an update without you.

The current version is shown beside **About** in the window header. **About** links to the core repository and displays the OpenSPMouse license, original artwork dedication, and the notices for bundled .NET/WPF and the optional Zadig/libwdi utility. The installer keeps the full notice files available offline on the **Licenses and notices** tab.
