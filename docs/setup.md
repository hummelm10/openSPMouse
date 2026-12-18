# Windows setup and rollback

These steps change only the USB display interface of a SpacePilot Pro. Read the entire rollback section before changing a driver binding.

The current [standalone installer](installer-plan.md) is self-contained. Its experimental one-step helper selects Windows' signed inbox WinUSB driver for the exact `MI_00` display child and leaves `MI_01` on HID. It also bundles verified Zadig as an explicit fallback. The automatic bind and rollback still need the [manual installer test](installer-test-checklist.md), including a Windows 10 check.

## Build and prepare

1. Build with the .NET 10 SDK: `dotnet build OpenSPMouse.slnx -c Release`.
2. If you previously used 3DxWare and want to preserve its profiles, copy `%APPDATA%\3Dconnexion\3DxWare\Cfg` to a private backup location. Keep those XML files out of this Git repository. A legacy 3DxWare installation is not required for OpenSPMouse.
3. In Device Manager, verify the display child has hardware ID `USB\VID_046D&PID_C629&MI_00`. Verify the input child is `USB\VID_046D&PID_C629&MI_01` (and its HID collection). Record the current display driver's name and INF path. A legacy installation may use Logitech `LGPBTDD`; the INF name varies by PC.
4. If 3DxWare is installed, stop or uninstall it when switching to OpenSPMouse so both programs do not issue button actions. Also close Logitech LCD Manager (`LCDMon.exe`) if it remains active. OpenSPMouse warns when `3DxService.exe`, `3dxnlserver.exe`, or `LCDMon.exe` is still running. Fusion may relaunch these processes when it starts or restarts; stop them again through Task Manager or Windows Services and wait for the warning to clear. OpenSPMouse does not terminate them. If you change the LCD binding, keep the prior driver package for rollback. Confirm Windows still exposes the input HID collection.

## Bind the display to WinUSB

If `MI_00` already uses WinUSB and the app reports the LCD connected, skip this step. Otherwise complete the guided LCD setup before the installer's Finish page, or choose **Set up LCD** in the app or **Configure SpacePilot Pro LCD** from its Start menu group later. Run it again if moving to another USB port leaves **Input: Connected** but **LCD: Unavailable**. The helper verifies the exact display child and Microsoft HID on both `MI_01` children, records the prior binding, and asks for confirmation and Windows elevation. It selects the inbox WinUSB driver without a device list or PowerShell typing. If Windows asks for a restart or the helper asks you to reconnect the device, do so before checking the LCD. The separate **LCD setup manual fallback** shortcut opens bundled [Zadig](https://zadig.akeo.ie/) only when needed; select only **SpacePilot PRO LCM (Interface 0)** with USB ID `046D:C629:00` there.

OpenSPMouse itself runs in the signed-in user's desktop session; it should not need elevation. Its device status page should show both input and display as connected. The profile importer only reads a selected XML file and never changes it.

LCD brightness defaults to 100%. Adjust it with the GUI brightness buttons or press the bezel Settings key and use Left/Right on the Brightness row; the setting is saved in `%APPDATA%\OpenSPMouse\profiles.json`.

On the LCD, press Menu to choose Function Keys, Picture Viewer, or Clock. Use Up/Down to choose and OK to open; Back returns to the function page. Set the Picture Viewer folder, slide interval, clock format, and automatic idle delay in the desktop **LCD preview** tab. Clock appears automatically when the idle picture folder has no images.

## Rollback

Close OpenSPMouse. The interactive app uninstaller offers LCD cleanup, or you can choose **Restore SpacePilot Pro LCD driver** from its Start menu group first. The helper removes an OpenSPMouse-owned inbox binding from only the exact `MI_00` child. For a Zadig package, it removes the package only if its INF names `MI_00` alone and no other device uses it. A pre-existing Microsoft WinUSB binding stays in place. If Windows requests a restart, restart and run the uninstaller again. Reconnect the device afterward so Windows can select a saved vendor driver, or reinstall your saved legacy 3DxWare package if you want its LCD driver back. Verify `MI_01` still works. The uninstaller offers to keep or delete `profiles.json`; restore your backup if you chose a blank-slate test.

The device does not advertise the WinUSB compatible ID, so Windows will not choose the inbox driver on its own. The helper follows Microsoft's [manual class-driver and interface-GUID procedure](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/winusb-installation) for the exact child. The [installer plan](installer-plan.md) tracks clean-machine verification and a signed exact-device package if this inbox approach fails.
