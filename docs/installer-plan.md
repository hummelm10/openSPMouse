# Windows installer plan

The release goal is a simple standalone core installer for a clean Windows 10 or 11 x64 PC, plus a separate Fusion add-in installer intended for public distribution. A combined core/Fusion bundle is for local testing only and is not a GitHub release. The core installer must bind only the SpacePilot Pro LCD child (`USB\VID_046D&PID_C629&MI_00`) to WinUSB. The six-axis and button child (`MI_01`) stays on Windows HID. A user should need neither the .NET runtime nor Zadig. The app is user-mode; `winusb.sys` is part of Windows, so this project does not need a custom kernel driver.

## Current build

`packaging/build-installer.ps1` publishes the .NET 10 WPF app self-contained for `win-x64`. Inno Setup wraps the publish folder into a per-user EXE installer. On a fresh install with no retained profile file, its Tasks page offers independent sign-in startup and direct-to-tray choices, both initially off. A headless app command applies those choices to the versioned profile and per-user Run entry before the normal launch; upgrades leave existing choices alone. Its information page explains the LCD driver, and the guided LCD step runs as part of normal interactive installation before the Finish page and app launch. An absent device or declined permission explicitly defers the LCD; unattended silent installation skips the interactive step. The one-step helper selects Windows' signed inbox **WinUsb Device** model through SetupAPI for the exact present `MI_00` child, registers OpenSPMouse's interface GUID, restarts that child, and verifies `MI_01` remains on Microsoft HID. It needs no .NET runtime, external driver download, Zadig selection, or PowerShell typing on the destination PC. The bundled Akeo-signed Zadig 2.9 executable and matching GPL source remain an explicit manual fallback if Windows rejects automatic selection. On December 17, 2026, the helper successfully bound the unbound `MI_00` child on the Windows 11 development PC when launched from its installed Start-menu shortcut; the app reconnected and drew the LCD page without restarting. A later clean preview.11 install also completed this guided binding before Finish with both app connection statuses and the physical LCD page working.

On that same Windows 11 PC, a preview.9 to preview.11 upgrade preserved the working LCD binding. Preview.11 then prompted for tray exit before driver removal, removed its app-owned `MI_00` WinUSB binding after consent, and left both `MI_01` children on Microsoft HID. After the user reconnected the device, `MI_00` was unbound; the app process, installation folder, uninstall entry, and active profile file were gone. A clean preview.11 reinstall restored `MI_00` WinUSB and the LCD page through the integrated installer step. Preview.12 was then tested from a clean state: it offered both launch choices off by default, and the user's selected sign-in and direct-to-tray settings persisted in schema 16 and a quoted per-user Run entry. Its guided LCD setup ran before Finish, bound only `MI_00` to Microsoft `winusb.inf`, left both `MI_01` children on Microsoft `input.inf`, created exactly one `before-inbox` snapshot, and started the app in the tray with Input/LCD Connected. On consented uninstall, it removed the app process, installation folder, uninstall entry, active profile, Run entry, and driver-state folder. `MI_00` was unbound afterward and `MI_01` remained on HID.

Preview.13 was upgraded over preview.12 with both launch choices and the working LCD preserved. During a live consented uninstall, its **Removing the SpacePilot Pro LCD binding (MI_00)** window stayed visible until completion. After unplug/reconnect, `MI_00` was unbound, both `MI_01` children remained on Microsoft HID, and the app process, installation folder, uninstall entry, profile, per-user Run entry, and driver-state folder were absent. A clean preview.13 reinstall restored the LCD before Finish, launched directly to the tray, saved both launch choices, and left exactly one new `before-inbox` snapshot. The user confirmed Input/LCD Connected and the physical LCD page. After the SpacePilot moved to a motherboard USB port, its LCD needed setup again; input remained available. Formal bind and rollback verification on a second port, an actual Windows sign-in launch, and Windows 10 remain untested.

Preview.14 is a private prerelease built from `f088e22`. It adds an in-app version and About view with offline license notices, starts the LCD on its app chooser, and prevents cap startup readings from dismissing that chooser or Settings. Its smaller clock shifts and rendered-frame bounds test address clipping in preview.13. The local 340-test suite, GitHub Windows build, and installer build passed. The user installed preview.14 over preview.13 and reported the in-place upgrade worked. A separate physical LCD check and Windows sign-in retest remain pending.

Preview.15 adds saved Onshape shortcut pages per browser document element, tighter focus and tab routing, and LCD port-change setup guidance. The extension and native host remain manually installed source experiments and are not part of the core installer. The user installed the downloaded installer over preview.14 on Windows 11; About showed preview.15, Input/LCD stayed Connected, and the saved profile file was unchanged. The installed app followed the three saved Onshape pages and dispatched a matching numbered shortcut once. See the [preview.15 notes](releases/0.1.0-preview.15.md).

Preview.16 is published as a separate core prerelease, paired with the separate [Fusion add-in preview.6](https://github.com/hummelm10/openSPMouse-fusion/releases/tag/fusion-v0.1.0-preview.6). It adds the project mark to the LCD Stopped frame and includes an off-by-default, limited Onshape keyboard cap fallback. The browser extension and native host still require manual setup; the core installer does not set them up. The source build passed initial Part Studio and Assembly pan, yaw, pitch, and zoom checks, but it has no roll or simultaneous axes. Preview.16 installation, physical Stopped-frame rendering, and the new core/Fusion pair still need live checks. See the [preview.16 notes](releases/0.1.0-preview.16.md).

On the Windows 11 development PC, the standalone core uninstaller removed the app, saved profile file, and exact `MI_00` WinUSB package after the user chose those options. Both `MI_01` children stayed on Microsoft `input.inf`. A normal interactive reinstall from the unbound display state completed without PowerShell typing; the user selected Interface 0 in bundled Zadig, then confirmed both app connection statuses and the physical LCD page. A subsequent core upgrade preserved the saved profile file byte-for-byte. The standalone Fusion add-in installer placed its files in Fusion's AddIns folder without creating a duplicate in the other standard location. This is a one-PC Windows 11 check, not clean Windows 10 or unsigned-download validation.

After removing 3DxWare on the Windows 11 development PC, both the present `USB\VID_046D&PID_C629&MI_01` child and its `HID\VID_046D&PID_C629&MI_01` collection use Microsoft `input.inf` (driver version `10.0.26100.10068`). The user physically confirmed all six axes and buttons work in SolidCraft with this inbox HID binding. Windows 10 and clean-machine HID operation remain untested; this result does not close the signed `MI_00` driver or installer gates below.

## Automatic inbox prototype

Microsoft [documents](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/winusb-installation) a manual Device Manager choice of the inbox **WinUsb Device** class driver, followed by setting `DeviceInterfaceGUIDs` under the exact display child's `Device Parameters` and reconnecting on the same USB port. The device does not advertise the `USB\MS_COMP_WINUSB` compatible ID, so Windows will not choose it automatically. The prototype uses a classless SetupAPI device set, searches only `winusb.inf`, verifies the Microsoft generic WinUSB model and exact hardware ID, then uses [DiInstallDevice](https://learn.microsoft.com/en-us/windows/win32/api/newdev/nf-newdev-diinstalldevice) for the present `MI_00` instance. A read-only audit found that candidate on the development PC. The installer marks only a binding it creates; uninstall uses [DiUninstallDevice](https://learn.microsoft.com/en-us/windows/win32/api/newdev/nf-newdev-diuninstalldevice) on that exact LCD child, leaving the Windows inbox INF and `MI_01` in place. Binding and rollback passed once on the Windows 11 development PC. Per-port GUID behavior and clean Windows 10/11 installs remain untested. The earlier Zadig reinstall did not validate this automatic path.

## Build

Build with the .NET 10 SDK and Inno Setup 6.3 or newer:

```powershell
.\packaging\build-installer.ps1 -Version 0.1.0-preview.16
```

Replace the example version with the intended release version. The EXE is written to `artifacts/installer/`. Use `-PublishOnly` to check the self-contained publish when Inno Setup is unavailable. Neither build mode changes a USB driver binding. The script requires an explicit version and checks that the published EXE reports it before packaging.

## Gate for the final installer

1. Test the automatic inbox step and exact-child removal on the Windows 11 development PC from a clean-unbound MI_00 state. Confirm the app LCD and bezel keys, and verify MI_01 HID never changes. Check upgrade, cancellation, existing WinUSB, device unplugged, and a prior Logitech LCD binding. Test a second USB port because the GUID setting may be per device instance.
2. Test the installer on a clean Windows 10 x64 system and a clean Windows 11 x64 system without a .NET runtime or SDK. Verify the separately downloaded core and Fusion installers, Fusion auto-start, rollback, and profile preservation. The present machine cannot substitute for these clean-system checks.
3. If the inbox class selection fails on either supported OS or conflicts with the vendor package, validate the [original exact-MI_00 INF source](../drivers/README.md) and establish a retail-appropriate signed catalog. Microsoft's dashboard route is [Windows Hardware Compatibility Program](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/driver-signing-offerings) certification with HLK testing; registration requires an organization and EV certificate. A Zadig/libwdi self-signed catalog is not trusted on a clean PC. `pnputil /add-driver ... /install` cannot force a lower-ranked driver over Logitech's package, so the signed path must still select the exact device and verify both interfaces.
4. Authenticode-sign the desktop EXE and final setup EXE with a publisher certificate, then test the actual download path for Windows SmartScreen reputation and installer prompts. The current prototype EXE is unsigned; its successful launch on this development PC does not establish a smooth clean-machine download experience.

The installer does not stage the source-only INF, a locally exported driver, or a self-signed Zadig package automatically. The manual Zadig path remains available if inbox selection fails. The uninstaller removes only a verified app-owned inbox binding or uniquely matched third-party `MI_00` package after consent; a silent uninstall preserves the binding and profiles. [Windows Update targeting](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/establish-relationship-for-chid-targeting) of Logitech's hardware ID may require an owner relationship if a future signed package is used.

## 1.0 release-candidate gate

Use `1.0.0-rc.1` for the acceptance build and reserve `1.0.0` for a build that
passes the gates. Build the core and Fusion installers separately from
recorded source commits; a combined personal installer remains local-only.
Repeat the deferred Fusion and SolidCraft physical checks, then test the exact
downloaded installer assets, clean installation and rollback on Windows 10 and
11 x64, a second USB port, and Windows sign-in startup. No Windows 10 physical
test machine is currently available. Stable 1.0 targets Fusion, MitCad, and
SolidCraft with the core profile and LCD features. Onshape is experimental and
does not block that release. Windows 10 x64 compatibility remains an intended
goal, but [Microsoft's .NET 10 support list](https://learn.microsoft.com/en-us/dotnet/core/install/windows#supported-versions)
currently limits Windows 10 support to LTSC and Enterprise editions. The
release's Windows 10 claim must reflect that platform limit and the physical
test results. The source-only mouse-gesture experiment failed its
live usability check and has injection disabled. A separate opt-in,
pointer-free keyboard fallback passed initial Part Studio and Assembly pan,
yaw, pitch, and zoom checks, but cannot roll or move multiple axes
simultaneously. Preview.16 includes it off by default, but does not install its
required development extension or native host. A permitted
continuous-camera adapter, physical acceptance, and a tested end-user browser
setup remain prerequisites before claiming full Onshape support.

## Optional Onshape browser support

Keep the original browser identity extension and native host in the core source
repository. They share the core license and release cadence. The current
unpacked extension is a development prototype and is not in preview.16's
installer. A later installer can offer an **Install Onshape support** choice,
place the native host, register its exact per-user Chrome/Edge native-messaging
manifest, and open the extension's store page for the user's browser profile.
If Chrome or Edge is absent, the choice should explain that browser setup can
be completed later. The core app must still work without the extension.

On Windows, Chrome's normal distribution route requires a reviewed Chrome Web
Store listing; unlisted visibility is allowed but has the same review
requirements as public visibility. Publishing requires a developer account
and a one-time registration fee. Local unpacked loading is for development,
and self-hosted installs require a managed browser. A Windows external install
from the store still asks the browser user to enable it. The installer should
never claim to silently add a local CRX. Use the final store-assigned extension
ID in the native-host allowlist; the current unpacked ID is not a release ID.
If Edge support is advertised, publish or provide a supported store path and
test it in Edge rather than assuming the Chrome test applies.
Chrome installs extensions per browser profile, so the app should report when
the native host is present but the Onshape extension has not connected. During
uninstall, remove the host files and only the registration this installer owns;
guide the user to remove a separately installed browser extension if desired.
Do not include the optional step in a release until live tab switching,
shortcuts, motion ownership, and distribution checks pass. Keep any later
undocumented browser-motion adapter isolated until its protocol and release
terms have been reviewed.

### Optional installer contract

The eventual Onshape option must be a browser setup step, not a prerequisite
for the SpacePilot HID or LCD setup. The core installer should keep its default
profiles and all three Onshape shortcut pages even when the option is skipped
or no supported browser is installed. The Onshape page in the desktop app must
say that its shortcuts require the separate browser bridge and that six-axis
navigation is unavailable until a supported camera adapter is shipped.

1. After the browser-store package has a stable ID, build a self-contained
   native host with the core release. Put its executable, its configuration,
   and its manifest under the app's install directory. Generate
   `allowed_origins` and the host's own allowlist from **only** the published
   extension ID for each browser. Use exact `chrome-extension://<id>/` entries;
   no wildcard or unpacked-development ID belongs in a release installer.
2. Offer a clearly named **Set up Onshape browser support** choice. If the
   user selects it, register the host under that user's Chrome or Edge
   `NativeMessagingHosts` key only for browsers with a tested extension path.
   The manifest must point to the installed host and use `type: "stdio"`.
   Never overwrite an existing registration with a different manifest path;
   report the conflict and leave it untouched. Record which exact values this
   installer created so upgrades can replace them and uninstall can remove
   only those values.
3. Open the matching browser-store listing and explain that the user must
   enable the extension in the browser profile they use for Onshape. No
   PowerShell entry, unpacked-extension step, manual JSON edit, or CRX file
   selection belongs in this end-user flow. If the browser is absent, defer its
   setup without creating that browser's registration. If it is closed, leave
   the host ready and provide a **Finish browser setup** action for later.
   Do not infer that a registration alone proves the extension is installed.
4. After the user opens a document, confirm a fresh active signal from the
   extension and show the Onshape page. With no fresh signal, show a waiting or
   missing-bridge status and leave the browser's other pages on Global. Keep
   host registration detection distinct from live extension connectivity.
5. On upgrade, preserve the user's browser choice and replace only the host
   files and registrations owned by this installation. On uninstall, stop the
   host, remove its files and owned registrations, and explain that Chrome or
   Edge manages the extension separately. Never remove a browser profile,
   another extension, a manually registered host, or the core HID/LCD binding
   as part of the optional Onshape cleanup.

Before release, test a clean install, upgrade, uninstall, missing browser,
missing extension, disabled extension, multiple browser profiles, and a
pre-existing conflicting host registration. The current unpacked prototype
and per-user source registration do not satisfy this installer contract.

Sources: [Chrome extension distribution](https://developer.chrome.com/docs/extensions/how-to/distribute),
[Windows extension install options](https://developer.chrome.com/docs/extensions/how-to/distribute/install-extensions),
[Chrome Web Store visibility and review](https://developer.chrome.com/docs/webstore/cws-dashboard-distribution),
[developer registration](https://developer.chrome.com/docs/webstore/register/),
[Edge Add-ons publishing](https://learn.microsoft.com/en-us/microsoft-edge/extensions/publish/publish-extension),
and [native messaging hosts](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging).

References: [Microsoft WinUSB INF installation](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/winusb-installation), [driver catalog signatures](https://learn.microsoft.com/en-us/windows-hardware/drivers/install/catalog-files), [driver signature categories](https://learn.microsoft.com/en-us/windows-hardware/drivers/install/signature-categories-and-driver-installation), [driver signing options](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/driver-signing-offerings), [Hardware Developer Program registration](https://learn.microsoft.com/en-us/windows-hardware/drivers/dashboard/register-for-the-hardware-program), [PnPUtil ranking behavior](https://learn.microsoft.com/en-us/windows-hardware/drivers/devtest/pnputil-command-syntax), [self-contained .NET deployment](https://learn.microsoft.com/en-us/dotnet/core/deploying/), [Inno Setup compiler](https://jrsoftware.org/inno-setup/documentation/topic_compilercmdline.htm).
