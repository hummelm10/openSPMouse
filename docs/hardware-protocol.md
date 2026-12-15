# SpacePilot Pro hardware notes

OpenSPMouse targets USB `046D:C629`. On the development machine, Windows enumerates the USB composite device with a HID child at `MI_01` and a Logitech LCD child at `MI_00`. The implementation uses Windows Raw Input for HID and WinUSB for the display child; no vendor SDK, binary, or artwork is included.

## Publicly documented observations

The independently measured [3dxdisp-pro protocol notes](https://github.com/MiguelDLM/3dxdisp-pro#how-it-works-the-interesting-part) describe a 320×240 RGB565 display sent to bulk OUT endpoint `0x02` as a 512-byte header plus 153,600 pixel bytes. The device scans its panel in transposed landscape order. The same notes document a brightness control transfer (`0x41`, request `0x0A`, value 0–100), bezel key bitmasks on interrupt IN endpoint `0x81`, and only five physical function keys whose secondary assignments are created in software. The packet header bytes in `SpacePilotProDisplay` are protocol constants taken from that published observation; the transfer and pixel conversion code was written independently for this project.

The common HID report layout used by the parser is report `0x01` for three signed little-endian translation axes, `0x02` for three rotation axes, and `0x03` for the button bitfield. That layout is also documented by [OpenNDOF](https://github.com/bpmcgill/OpenNDOF#hid-report-format-3dconnexion-common-protocol). The current normalization scale of 350 is provisional until checked against raw reports from this specific SpacePilot Pro. Physical button identifiers are one-based in OpenSPMouse, so the five reported function key bits 12–16 appear as keys 13–17. Their long-press assignments are synthesized by the profile engine.

## Windows transport

[Microsoft's Raw Input API](https://learn.microsoft.com/en-us/windows/win32/inputdev/raw-input) supplies HID input to a hidden WPF window. The LCD transport enumerates the interface GUID registered by the manually installed WinUSB driver and opens only a path containing `VID_046D&PID_C629&MI_00`. The [WinUSB installation documentation](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/winusb-installation) describes the interface GUID mechanism. The existing Logitech LCD driver must be rebound before the display transport can be tested; the HID child must retain its Windows HID binding.

## Verification status

- Confirmed locally: USB VID/PID and both interface IDs from Windows Plug and Play; an isolated Windows Raw Input probe discovers the attached HID device and reports a clean connection/stop cycle. A 15-second physical check produced 320 moving frames across all six axes and 9 rest frames. Each of the five function keys produced one press and one release at one-based IDs 13, 14, 15, 16, and 17.
- Automated: HID parser edge cases and LCD transfer header/orientation fixtures.
- Pending live verification: raw axis report values, the provisional normalization scale, WinUSB display transfer, bezel keys, brightness, unplug/replug, and rollback. `dotnet run --project tools/HardwareProbe/HardwareProbe.csproj -c Release` records a compact 15-second summary to the ignored `local-data/` directory.

Keep private raw captures and user XML files under ignored `captures/raw/` or `local-data/`; only sanitized test fixtures belong in Git.
