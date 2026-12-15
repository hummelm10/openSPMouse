# Windows setup and rollback

These steps change only the USB display interface of a SpacePilot Pro. Read the entire rollback section before changing a driver binding.

## Build and prepare

1. Build with the .NET 10 SDK: `dotnet build OpenSPMouse.slnx -c Release`.
2. Copy your existing profile folder (`%APPDATA%\3Dconnexion\3DxWare\Cfg`) to a private backup location. Keep those XML files out of this Git repository.
3. In Device Manager, verify the display child has hardware ID `USB\VID_046D&PID_C629&MI_00`. Verify the input child is `USB\VID_046D&PID_C629&MI_01` (and its HID collection). Record the current display driver's name and INF path. On the development machine it is Logitech `LGPBTDD`; the INF name may differ on other PCs.
4. Stop or uninstall 3DxWare when switching to OpenSPMouse so both programs do not issue button actions. Also close Logitech LCD Manager (`LCDMon.exe`) if it remains active. OpenSPMouse warns when `3DxService.exe`, `3dxnlserver.exe`, or `LCDMon.exe` is still running. Fusion may relaunch these processes when it starts or restarts; stop them again through Task Manager or Windows Services and wait for the warning to clear. OpenSPMouse does not terminate them. Keep the 3DxWare installer or exported driver package for rollback. Confirm Windows still exposes the input HID collection.

## Bind the display to WinUSB

Use the official [Zadig](https://zadig.akeo.ie/) utility as administrator. Enable **Options > List All Devices**, select the SpacePilot Pro **interface `MI_00`**, and inspect its USB hardware ID before choosing **WinUSB > Replace Driver**. Do not select the composite parent or `MI_01` input interface. Replug the device, then verify Device Manager still shows the HID input interface and now shows WinUSB on `MI_00`.

OpenSPMouse itself runs in the signed-in user's desktop session; it should not need elevation. Its device status page should show both input and display as connected. The profile importer only reads a selected XML file and never changes it.

## Rollback

Close OpenSPMouse. In Device Manager, restore the recorded display driver through **Update driver > Browse my computer > Let me pick**, or reinstall the saved 3DxWare package, then replug the device. Verify `MI_00` is no longer bound to WinUSB and `MI_01` still works. Restore your backed-up profile folder if you changed it while testing.

WinUSB needs a matching driver package for devices that do not advertise the WinUSB compatible ID; a signed first-party package and streamlined installer are follow-on work. [Microsoft WinUSB installation guidance](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/winusb-installation).
