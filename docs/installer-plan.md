# Windows installer plan

The release goal is one installer for a clean Windows 10 or 11 x64 PC. It must install the desktop app and bind only the SpacePilot Pro LCD child (`USB\VID_046D&PID_C629&MI_00`) to WinUSB. The six-axis and button child (`MI_01`) stays on Windows HID. A user should need neither the .NET runtime nor Zadig. The app is user-mode; `winusb.sys` is part of Windows, so this project does not need a custom kernel driver.

## Current build

`packaging/build-installer.ps1` publishes the .NET 10 WPF app self-contained for `win-x64`. Inno Setup wraps the publish folder into a per-user EXE installer and shows the LCD setup guide after installation. The resulting installer needs no .NET runtime on the destination PC. It does **not** include a trusted MI_00 driver package and therefore does not yet meet the one-step clean-machine goal. The guided Zadig step is temporary; once a signed installer ships, Zadig remains a development and recovery tool.

Build with the .NET 10 SDK and Inno Setup 6.3 or newer:

```powershell
.\packaging\build-installer.ps1 -Version 0.1.0
```

The EXE is written to `artifacts/installer/`. Use `-PublishOnly` to check the self-contained publish when Inno Setup is unavailable. Neither build mode changes a USB driver binding.

## Gate for the final installer

1. Validate the [original WinUSB INF source](../drivers/README.md), which matches **only** `USB\VID_046D&PID_C629&MI_00` and registers a stable device interface GUID read by OpenSPMouse. Keep the Logitech/3Dconnexion driver files, generated Zadig certificates, and local DriverStore exports out of the package.
2. Obtain a Microsoft-trusted signature for the INF's catalog. Microsoft's current Hardware Developer Program registration requires an organization and EV code-signing certificate; submit the package for attestation signing through Partner Center. A Zadig/libwdi-generated catalog is signed with a certificate trusted on the machine that generated it, not a broadly trusted public release certificate. The publisher account, EV certificate, and returned signed catalog are presently missing. Confirm Microsoft accepts a submission for this third-party USB hardware ID before promising automatic binding.
3. Add an elevated, device-specific driver step to the installer **only after** the signed package exists. Preflight the connected child's exact hardware ID, current binding, and signature; skip if `MI_00` is already on a suitable WinUSB package. Stage the signed INF, select it for the exact `MI_00` instance, and verify both `MI_00` WinUSB and `MI_01` HID afterward. `pnputil /add-driver ... /install` alone cannot force a lower-ranked driver over the Logitech package, so the final method must be tested on both existing-driver and clean installations.
4. Test the installer on clean Windows 10 and 11 x64 VMs with no .NET runtime or SDK, and on PCs with both the old Logitech LCD binding and an existing WinUSB binding. Check the LCD, bezel keys, six-axis HID, and app launch. Include upgrade and rollback validation before calling the combined installer complete.
5. Authenticode-sign the desktop EXE and final setup EXE with a publisher certificate, then test the actual download path for Windows SmartScreen reputation and installer prompts. The current prototype EXE is unsigned; its successful launch on this development PC does not establish a smooth clean-machine download experience.

The Microsoft attestation route is the planned way to avoid an extra unknown-publisher driver prompt. Microsoft also documents CA-signed third-party driver catalogs that an administrator can approve, but this INF-only WinUSB route has not been validated on clean Windows 10/11 and may require a publisher trust prompt. The signed driver package and installer are separate build artifacts until the chosen route passes clean-machine tests. No current script installs a locally exported or self-signed package onto another PC.

References: [Microsoft WinUSB INF installation](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/winusb-installation), [driver catalog signatures](https://learn.microsoft.com/en-us/windows-hardware/drivers/install/catalog-files), [driver signature categories](https://learn.microsoft.com/en-us/windows-hardware/drivers/install/signature-categories-and-driver-installation), [Hardware Developer Program registration](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/register-for-the-hardware-program), [attestation signing](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/code-signing-attestation), [PnPUtil ranking behavior](https://learn.microsoft.com/en-us/windows-hardware/drivers/devtest/pnputil-command-syntax), [self-contained .NET deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/), [Inno Setup compiler](https://jrsoftware.org/inno-setup/documentation/topic_compilercmdline.htm).
