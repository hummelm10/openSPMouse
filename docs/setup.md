# Windows setup and rollback

These steps change only the USB display interface of a SpacePilot Pro. Read the entire rollback section before changing a driver binding.

The release target is a [single clean-machine installer](installer-plan.md) that includes the app and a retail-appropriate signed `MI_00` WinUSB package. The current app installer is self-contained and bundles a verified Zadig utility with a guided LCD helper, but it still needs the manual LCD driver step below. Zadig is a development and recovery path until the signed package and installer are verified.

## Build and prepare

1. Build with the .NET 10 SDK: `dotnet build OpenSPMouse.slnx -c Release`.
2. If you previously used 3DxWare and want to preserve its profiles, copy `%APPDATA%\3Dconnexion\3DxWare\Cfg` to a private backup location. Keep those XML files out of this Git repository. A legacy 3DxWare installation is not required for OpenSPMouse.
3. In Device Manager, verify the display child has hardware ID `USB\VID_046D&PID_C629&MI_00`. Verify the input child is `USB\VID_046D&PID_C629&MI_01` (and its HID collection). Record the current display driver's name and INF path. A legacy installation may use Logitech `LGPBTDD`; the INF name varies by PC.
4. If 3DxWare is installed, stop or uninstall it when switching to OpenSPMouse so both programs do not issue button actions. Also close Logitech LCD Manager (`LCDMon.exe`) if it remains active. OpenSPMouse warns when `3DxService.exe`, `3dxnlserver.exe`, or `LCDMon.exe` is still running. Fusion may relaunch these processes when it starts or restarts; stop them again through Task Manager or Windows Services and wait for the warning to clear. OpenSPMouse does not terminate them. If you change the LCD binding, keep the prior driver package for rollback. Confirm Windows still exposes the input HID collection.

## Bind the display to WinUSB

If `MI_00` already uses WinUSB and the app reports the LCD connected, skip this step. Otherwise choose **Configure SpacePilot Pro LCD** from the installed app's Start menu group. Its helper verifies the exact `MI_00` child and Microsoft HID on `MI_01`, records the prior binding, and launches the bundled official [Zadig](https://zadig.akeo.ie/) utility after your confirmation. Enable **Options > List All Devices**, select the SpacePilot Pro **interface `MI_00`**, and inspect its USB hardware ID before choosing **WinUSB > Replace Driver**. Do not select the composite parent or `MI_01` input interface. Replug the device, then verify Device Manager still shows the HID input interface and now shows WinUSB on `MI_00`.

OpenSPMouse itself runs in the signed-in user's desktop session; it should not need elevation. Its device status page should show both input and display as connected. The profile importer only reads a selected XML file and never changes it.

LCD brightness defaults to 100%. Adjust it with the GUI brightness buttons or press the bezel Settings key and use Left/Right on the Brightness row; the setting is saved in `%APPDATA%\OpenSPMouse\profiles.json`.

On the LCD, press Menu to choose Function Keys, Picture Viewer, or Clock. Use Up/Down to choose and OK to open; Back returns to the function page. Set the Picture Viewer folder, slide interval, clock format, and automatic idle delay in the desktop **LCD preview** tab. Clock appears automatically when the idle picture folder has no images.

## Rollback

Close OpenSPMouse. Before uninstalling the app, choose **Restore SpacePilot Pro LCD driver** in its Start menu group. The helper removes a third-party WinUSB package only if the exact `MI_00` child is its sole installed user and the INF names no other hardware ID; it asks for approval in a Windows dialog and may request administrator approval. If it declines removal, restore the prior driver through Device Manager **Update driver > Browse my computer > Let me pick**, or reinstall your saved legacy 3DxWare package if you had one. Replug the device and verify `MI_01` still works. The uninstaller offers to delete `profiles.json`; choose to keep it if you plan to reuse mappings. Restore your backed-up profile folder if you changed it while testing.

WinUSB needs a matching driver package for devices that do not advertise the WinUSB compatible ID. The signed interface-specific package and automated binding are tracked in the [installer plan](installer-plan.md). [Microsoft WinUSB installation guidance](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/winusb-installation).
