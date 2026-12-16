# SpacePilot Pro LCD setup on Windows

The SpacePilot Pro is a composite USB device. Six-axis input and buttons are on `MI_01`; the LCD and bezel keys are on `MI_00`. OpenSPMouse reads `MI_01` through Windows HID. The LCD needs the Windows WinUSB driver bound **only** to `USB\VID_046D&PID_C629&MI_00`.

The [current app installer](installer-plan.md) is self-contained and bundles the official Akeo-signed Zadig 2.9 utility and its corresponding source, but this release still uses a guided manual binding for the LCD. The planned final installer will include a retail-appropriate signed `MI_00` package. OpenSPMouse does not require legacy 3DxWare. If its Logitech LCD driver is present, changing the LCD binding temporarily replaces that driver and its applets; keep its installer available for rollback. Zadig generates a locally signed package and adds its certificate to Windows trust stores.

## Before changing the binding

1. In Device Manager, find the SpacePilot Pro LCD child. With legacy software installed, it may appear under **Logitech LCDs**; without it, the category can differ. Open **Properties → Details → Hardware Ids** and confirm the selected device contains `VID_046D&PID_C629&MI_00`.
2. Note its current driver provider/version and original INF file from **Properties → Details → Inf name**, if one is installed. Legacy installations may use Logitech `LGPBTDD`; the INF name varies by PC.
3. If you used 3DxWare and want to preserve its profiles, back up `%APPDATA%\3Dconnexion\3DxWare\Cfg` and `%LOCALAPPDATA%\3Dconnexion\3DxWare\Cfg`. OpenSPMouse's importer reads them without modifying them.
4. If installed, close the 3Dconnexion LCD applets and stop 3DxWare before using OpenSPMouse, so both applications do not handle the same buttons. Check Task Manager for Logitech LCD Manager (`LCDMon.exe`) and close it too if running.

## Bind the LCD interface

If `MI_00` already uses WinUSB and OpenSPMouse reports the LCD connected, skip these steps.

1. In the installed app's Start menu group, choose **Configure SpacePilot Pro LCD**. Its helper checks the exact `MI_00` child and Microsoft HID on `MI_01`, records the current binding, then opens the bundled Zadig after your confirmation. If you are running from source without the installer, download [Zadig from its official site](https://zadig.akeo.ie/) and run it as administrator. In Zadig, choose **Options → List All Devices** if the LCD child is hidden.
2. Select the **SpacePilot PRO LCM (Interface 0)** entry (some versions may call it LCD). Confirm Zadig shows USB ID `046D:C629:00` and its hardware ID in Device Manager is `USB\VID_046D&PID_C629&MI_00`. The current driver may be Logitech or none. **Do not select** the composite parent (`USB\VID_046D&PID_C629`) or the HID interface (`MI_01`).
3. Select **WinUSB** as the replacement driver and use **Replace Driver**. Replug the device if requested.
4. In Device Manager, confirm `MI_00` now uses WinUSB, while `MI_01` still enumerates as a HID input device. OpenSPMouse should report the LCD as connected and show a test frame.

Zadig generates and locally signs an interface-specific driver package. [Microsoft documents](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/winusb-installation) why WinUSB needs an interface GUID for a desktop app to find it.

## Restore the original LCD driver

Before uninstalling the app, choose **Restore SpacePilot Pro LCD driver** from its Start menu group if you want to remove its WinUSB binding. The helper can remove only a uniquely matched third-party package for the exact `MI_00` child after a Windows confirmation dialog and an administrator prompt if needed. It does not remove vendor drivers, shared packages, inbox drivers, or Zadig certificates. If it cannot verify safe removal, use **Update driver → Browse my computer → Let me pick** on `MI_00` and select the prior driver if offered. Otherwise reinstall your saved legacy 3DxWare package if you had one. Replug the SpacePilot Pro and verify `MI_01` remains HID. Your backed-up profile XML can be copied back if needed.

Never change the composite parent or `MI_01` to WinUSB. If the selected device does not clearly show `MI_00`, stop and identify it in Device Manager first.
