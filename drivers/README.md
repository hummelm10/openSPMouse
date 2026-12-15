# SpacePilot Pro LCD WinUSB package

[`SpacePilotProLcd.inf`](SpacePilotProLcd.inf) is an original, source-only INF for the SpacePilot Pro LCD child. It matches exactly `USB\VID_046D&PID_C629&MI_00` on Windows 10/11 x64 and registers device interface GUID `{2e638c59-1885-4cae-8252-bd8a4397abbb}`. The application reads `DeviceInterfaceGUIDs` from the MI_00 device parameters and enumerates that interface, so no application code change is needed for this GUID. `MI_01` stays on Windows HID. There is no custom `.sys`: the INF selects Windows' `winusb.sys`.

This is **not an installable release package**. The referenced catalog does not exist in this repository. Do not use a locally generated Zadig/libwdi catalog or export the current machine's DriverStore package. Those carry a certificate trusted only on the generating PC.

## Validate and generate a catalog

Install a recent [Windows Driver Kit](https://learn.microsoft.com/en-us/windows-hardware/drivers/download-the-wdk). Use its developer command prompt or add the WDK tools to `PATH`. Build in an ignored artifact directory so the source INF stays unmodified:

```powershell
$package = Join-Path (Get-Location) 'artifacts\driver-package\SpacePilotProLcd'
New-Item -ItemType Directory -Force $package | Out-Null
Copy-Item 'drivers\SpacePilotProLcd.inf' $package
infverif.exe /w (Join-Path $package 'SpacePilotProLcd.inf')
inf2cat.exe "/driver:$package" /os:10_VB_X64,10_NI_X64,10_GE_X64,10_25H2_X64
```

The `/os` identifiers here cover Windows 10 22H2 and Windows 11 21H2–25H2. Check the [Inf2Cat table](https://learn.microsoft.com/en-us/windows-hardware/drivers/devtest/inf2cat) for identifiers supported by the installed WDK and for later Windows builds. `Inf2Cat` creates an **unsigned** catalog. Neither tool installs a driver. If InfVerif reports an error, fix the source INF, recopy it, and rerun both tools. Update `DriverVer` and the registered provider name to the actual publisher before submission; every change requires a new catalog.

## Obtain a release signature

1. Register an organization with the [Windows Hardware Developer Program](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/register-for-the-hardware-program). Current Microsoft registration requires an EV code-signing certificate and Partner Center approval.
2. Place the INF and unsigned catalog under one package subfolder in a CAB, sign the CAB with the EV certificate, and submit it for [attestation signing](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/code-signing-attestation). Microsoft regenerates and returns a signed catalog. Confirm that Partner Center accepts this third-party hardware ID; this has not been tested.
3. Verify the returned [Microsoft signature](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/code-signing-validate), re-run INF validation, and test on clean Windows 10/11 x64 VMs. Keep the exact returned INF/CAT bytes together; editing either invalidates the signature.
4. Only after the signed package and device-specific binding procedure pass testing, add it to the [combined installer plan](../docs/installer-plan.md). The installer must preflight the exact MI_00 child and verify MI_01 HID afterward. `pnputil /add-driver ... /install` alone does not force a lower-ranked replacement of a legacy Logitech LCD driver.

Microsoft also describes CA-signed third-party catalogs that an administrator can approve when the publisher is not yet trusted. This may offer an alternate guided path for an INF-only package using inbox `winusb.sys`, but it has not been validated for this device and may show a driver trust prompt on clean PCs. The Microsoft attestation path above is the planned no-extra-publisher-prompt release path. See [driver signature categories](https://learn.microsoft.com/en-us/windows-hardware/drivers/install/signature-categories-and-driver-installation) and [kernel-mode signing scope](https://learn.microsoft.com/en-us/windows-hardware/drivers/install/driver-signing).

This folder contains no signing keys, signed binaries, vendor driver files, or generated catalogs. [Microsoft's WinUSB INF example](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/winusb-installation) defines the required `Include`, `Needs`, and `DeviceInterfaceGUIDs` directives.
