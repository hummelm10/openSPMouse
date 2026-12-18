# Separate installer test checklist

Use the two private GitHub prereleases separately: the [OpenSPMouse core installer](https://github.com/hummelm10/openSPMouse/releases/tag/v0.1.0-preview.15) first, then the [Fusion Add-In installer](https://github.com/hummelm10/openSPMouse-fusion/releases/tag/fusion-v0.1.0-preview.5). The Fusion package contains only the add-in. The core package contains the desktop app, stock profiles, and LCD setup. Preview.15 was upgraded over preview.14 on the Windows 11 development PC with the saved profile and LCD connection intact. This checklist covers follow-up clean-install checks; Windows 10 remains untested.

## Before installing

1. Save work and close Fusion, OpenSPMouse, and other CAD applications. For core preview.10 or earlier, use **Exit** on the OpenSPMouse tray icon before starting uninstall; its uninstaller may ask about the LCD driver before checking the running app.
2. Copy `%APPDATA%\OpenSPMouse\profiles.json` to a folder outside either repository if you want to keep your mappings. To test stock defaults from a blank slate, delete profiles during core uninstall only after making that copy.
3. Uninstall **OpenSPMouse Fusion Add-In** in Windows Installed apps. Then uninstall **OpenSPMouse**. If the core uninstaller offers LCD driver removal, choose **Yes**. Keep the SpacePilot connected, approve Windows elevation, and report any error dialog. No PowerShell text entry should be needed. If Windows says a restart is required, complete it before the new installation. Older previews may report PnPUtil code `3010` as an error even though it means removal completed and a restart is needed.
4. Confirm the old desktop app and Fusion add-in folder are gone. Close any OpenSPMouse process left open by the old uninstaller and restart before checking leftover files. In Device Manager, the input child `MI_01` should still work as a Microsoft HID device. The display child `MI_00` may be unbound until the new installer configures it.

## Install and check the core

1. Download the new core EXE from its private GitHub prerelease and run it interactively. On a fresh install, the launch choices should appear as two unchecked boxes. Choose either or both for this test; an upgrade or reinstall with retained profiles should preserve prior settings without showing these boxes. Before copying files, the installer should explain that LCD setup is part of the normal installation and names only `USB\VID_046D&PID_C629&MI_00`; `MI_01` HID stays unchanged. After copying files, the guided LCD step should request administrator approval and configure the LCD without a Finish-page checkbox, Zadig device selection, or PowerShell typing. If the device is absent, Retry or Cancel explicitly defers the LCD only. If Windows requests a restart or USB reconnect, complete that step before checking the LCD.
2. If setup reports that the inbox WinUSB class option is unavailable or verification fails, record the exact dialog and stop the clean-install check. The Start menu's **LCD setup manual fallback** can be used after we inspect the failure. Do not change `MI_01` or the composite parent in Device Manager.
3. Open OpenSPMouse. Check **Input: Connected** and **LCD: Connected**. The physical LCD should initially show **LCD Apps**; select Function Keys and check a numbered key, cap motion in a supported CAD app, and unplug/reconnect recovery. Check that the default profiles and LCD icons are present. If LCD setup was deferred, the app should show a direct **Set up LCD** action while HID input remains available.
4. Select the Fusion profile while Fusion is closed and the add-in is absent. Expect a prominent **red missing add-in** notice. The profile should still be editable.
5. In **App settings**, verify the two launch options match what you selected in the installer. If direct-to-tray was selected, the Finish-page app launch should show only a tray icon; double-click it to open the window, with input and LCD still connected. Check that selecting sign-in startup creates OpenSPMouse's per-user Run entry. Change either option in the app and verify it saves and updates that entry. A later upgrade should retain the current choices.

## Install and check Fusion separately

1. Download the Fusion-only EXE from the private Fusion repository's prerelease and install it while Fusion is closed.
2. With its files complete and Fusion still closed, the missing/disconnected banner should be absent. Open Fusion with a design. While Fusion is starting, the banner may briefly say **add-in not connected**; it should disappear after its auto-started add-in connects.
3. Check smooth cap pan/zoom/rotation, one dedicated view key, a numbered tap and hold action, and a Design tab or Sketch LCD page change. Close Fusion. The disconnected banner should disappear; it should return only if Fusion is running and the add-in fails to connect.

## Tray exit check

1. With OpenSPMouse still running in the tray, start the core installer again; when ready to remove the test install, start its uninstaller the same way. Each must ask you to exit OpenSPMouse first. The uninstaller must show that prompt **before** asking about LCD driver removal. Choose **Exit** from the tray icon, then click **Retry** in the uninstall prompt; the uninstaller must leave no tray process.
2. If choosing to remove the app-owned LCD binding, verify the uninstaller shows an **OpenSPMouse LCD removal** window with a moving progress bar while Windows removes the exact `MI_00` binding. It should close before the removal result appears, without a blank pause or PowerShell typing. If removal needs a restart or fails, its existing restart or continue/cancel choice must still appear.
3. If also deleting profiles, verify uninstall removes OpenSPMouse's `before-inbox-*.json` and `before-zadig-*.json` snapshots from `%LOCALAPPDATA%\OpenSPMouse\driver-state`. This worked for one app-owned inbox binding in preview.12; unrelated files in that directory must remain.

If a driver, app, or add-in step fails, send the exact dialog text and the last step completed. The driver installer must never bind `MI_01` to WinUSB. This prerelease test checks one Windows 11 device and USB port; Windows 10, another USB port, and a clean system still need testing. A signed exact-device package remains the fallback if inbox selection cannot meet those checks.
