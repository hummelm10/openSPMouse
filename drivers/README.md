# SpacePilot Pro LCD WinUSB package

[`SpacePilotProLcd.inf`](SpacePilotProLcd.inf) is an original, source-only INF for the SpacePilot Pro LCD child. It matches exactly `USB\VID_046D&PID_C629&MI_00` on Windows 10/11 x64 and registers device interface GUID `{2e638c59-1885-4cae-8252-bd8a4397abbb}`. The application reads `DeviceInterfaceGUIDs` from the MI_00 device parameters and enumerates that interface, so no application code change is needed for this GUID. `MI_01` stays on Windows HID. There is no custom `.sys`: the INF selects Windows' `winusb.sys`.

This is **not an installable release package**. The referenced catalog does not exist in this repository. Do not use a locally generated Zadig/libwdi catalog or export the current machine's DriverStore package. Their self-signed certificate is not trusted on a clean PC.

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

## Choose and validate a release signature

Microsoft's current [driver signing options](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/driver-signing-offerings) describe **HLK-tested WHCP certification** as the dashboard path for retail distribution. Register an organization with the [Windows Hardware Developer Program](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/register-for-the-hardware-program), which requires an EV certificate; run the relevant Windows HLK tests, create a signed HLK submission package, and submit it through Partner Center. Confirm the program accepts a package targeting this third-party USB hardware ID. Verify the returned [Microsoft signature](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/code-signing-validate) and test the exact INF/CAT bytes on clean Windows 10/11 x64 machines before bundling them.

An alternative worth testing is a publicly CA-signed Authenticode catalog for this INF-only package, which loads Microsoft's inbox `winusb.sys` and supplies no new kernel binary. Windows documents that a valid third-party signature can be accepted after an administrator approves an unknown publisher. Whether that route works on clean Secure Boot Windows 10/11 machines for this device and whether its trust prompt fits the installer experience remain **unverified**. Do not silently add a publisher certificate to the system trust stores. See [signature categories](https://learn.microsoft.com/en-us/windows-hardware/drivers/install/signature-categories-and-driver-installation) and [Authenticode catalogs](https://learn.microsoft.com/en-us/windows-hardware/drivers/install/authenticode).

Attestation signing is currently documented [for testing scenarios only](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/driver-signing-offerings); Microsoft does not publish attestation-signed drivers to Windows Update for retail audiences. Do not treat an attestation result as the assumed public release path.

Only after a release-acceptable signed package and device-specific binding procedure pass clean-machine tests should it be added to the [combined installer plan](../docs/installer-plan.md). Keep the exact signed INF/CAT bytes together; editing either invalidates the signature. The installer must preflight the exact `MI_00` child and verify `MI_01` HID afterward. `pnputil /add-driver ... /install` alone does not force a lower-ranked replacement of a legacy Logitech LCD driver.

## Inbox WinUSB installer prototype

[Microsoft documents](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/winusb-installation) a manual Device Manager path through **Update driver > Browse my computer > Let me pick > Universal Serial Bus devices > WinUsb Device**, followed by registering `DeviceInterfaceGUIDs` on the exact `MI_00` child and reconnecting. The core installer now includes an [automatic prototype](../packaging/WinUsbInboxBinding.cs) for that inbox model. Its read-only candidate audit passes on the development PC, but live automatic bind, rollback, Windows 10 behavior, and USB-port changes still need user testing. The source INF remains a separate fallback proposal and is not bundled as a signed package.

This folder contains no signing keys, signed binaries, vendor driver files, or generated catalogs. [Microsoft's WinUSB INF example](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/winusb-installation) defines the required `Include`, `Needs`, and `DeviceInterfaceGUIDs` directives.
