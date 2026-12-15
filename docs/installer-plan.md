# Windows installer plan

The release goal is one installer for a clean Windows 10 or 11 x64 PC. It must install the desktop app and bind only the SpacePilot Pro LCD child (`USB\VID_046D&PID_C629&MI_00`) to WinUSB. The six-axis and button child (`MI_01`) stays on Windows HID. A user should need neither the .NET runtime nor Zadig. The app is user-mode; `winusb.sys` is part of Windows, so this project does not need a custom kernel driver.

## Current build

`packaging/build-installer.ps1` publishes the .NET 10 WPF app self-contained for `win-x64`. Inno Setup wraps the publish folder into a per-user EXE installer and shows the LCD setup guide after installation. The resulting installer needs no .NET runtime on the destination PC. It does **not** include a trusted MI_00 driver package and therefore does not yet meet the one-step clean-machine goal. The guided Zadig step is temporary; once a signed installer ships, Zadig remains a development and recovery tool.

## Guided inbox alternative

Microsoft also [documents](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/winusb-installation) a manual Device Manager choice of the inbox **WinUsb Device** class driver, followed by setting `DeviceInterfaceGUIDs` under the exact display child's `Device Parameters` and reconnecting on the same USB port. Read-only SetupAPI probing on the development PC found that class driver for `MI_00`; this device does not advertise the `USB\MS_COMP_WINUSB` compatible ID, so Windows will not choose it automatically. A future guided helper can verify `USB\VID_046D&PID_C629&MI_00`, assist with the class selection, register this project's fixed interface GUID with elevation, and test the LCD and `MI_01` HID afterward. The manual class selection and per-port registry step need clean-machine validation. An automatic [DiInstallDevice](https://learn.microsoft.com/en-us/windows/win32/api/newdev/nf-newdev-diinstalldevice) bind remains an experiment until it works on a clean, initially unbound display child; the current machine already has a WinUSB binding and cannot establish that case.

## Build

Build with the .NET 10 SDK and Inno Setup 6.3 or newer:

```powershell
.\packaging\build-installer.ps1 -Version 0.1.0
```

The EXE is written to `artifacts/installer/`. Use `-PublishOnly` to check the self-contained publish when Inno Setup is unavailable. Neither build mode changes a USB driver binding.

## Gate for the final installer

1. Validate the [original WinUSB INF source](../drivers/README.md), which matches **only** `USB\VID_046D&PID_C629&MI_00` and registers a stable device interface GUID read by OpenSPMouse. Keep the Logitech/3Dconnexion driver files, generated Zadig certificates, and local DriverStore exports out of the package.
2. Establish a retail-appropriate catalog signature. Microsoft's dashboard route for retail distribution is [Windows Hardware Compatibility Program (WHCP)](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/driver-signing-offerings) certification with HLK testing; registration requires an organization and EV certificate. Microsoft now describes attestation signing as **for testing purposes only** and does not publish attestation-signed drivers to Windows Update for retail audiences. A publicly CA-signed catalog for this INF-only package that uses inbox `winusb.sys` may be an alternate direct-distribution route, but its behavior on clean Secure Boot Windows 10/11 machines, including publisher prompts, has not been validated. A Zadig/libwdi-generated self-signed catalog is not trusted on a clean PC. Confirm that the chosen route accepts this third-party USB hardware ID before promising automatic binding.
3. Add an elevated, device-specific driver step to the installer **only after** a release-acceptable signed package exists. Preflight the connected child's exact hardware ID, current binding, and signature; skip if `MI_00` is already on a suitable WinUSB package. Stage the signed INF, select it for the exact `MI_00` instance, and verify both `MI_00` WinUSB and `MI_01` HID afterward. `pnputil /add-driver ... /install` alone cannot force a lower-ranked driver over the Logitech package, so the final method must be tested on both existing-driver and clean installations.
4. Test the installer on clean Windows 10 and 11 x64 VMs with no .NET runtime or SDK, and on PCs with both the old Logitech LCD binding and an existing WinUSB binding. Check the LCD, bezel keys, six-axis HID, and app launch. Include upgrade and rollback validation before calling the combined installer complete.
5. Authenticode-sign the desktop EXE and final setup EXE with a publisher certificate, then test the actual download path for Windows SmartScreen reputation and installer prompts. The current prototype EXE is unsigned; its successful launch on this development PC does not establish a smooth clean-machine download experience.

The signed driver package and installer remain separate build artifacts until a retail-appropriate route passes clean-machine tests. The current app installer never stages or binds the source-only INF, a locally exported driver, or a self-signed Zadig package.

References: [Microsoft WinUSB INF installation](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/winusb-installation), [driver catalog signatures](https://learn.microsoft.com/en-us/windows-hardware/drivers/install/catalog-files), [driver signature categories](https://learn.microsoft.com/en-us/windows-hardware/drivers/install/signature-categories-and-driver-installation), [driver signing options](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/driver-signing-offerings), [Hardware Developer Program registration](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/register-for-the-hardware-program), [PnPUtil ranking behavior](https://learn.microsoft.com/en-us/windows-hardware/drivers/devtest/pnputil-command-syntax), [self-contained .NET deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/), [Inno Setup compiler](https://jrsoftware.org/inno-setup/documentation/topic_compilercmdline.htm).
