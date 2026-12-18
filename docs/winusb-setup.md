# SpacePilot Pro LCD setup on Windows

The SpacePilot Pro is a composite USB device. Six-axis input and buttons use Windows HID on `MI_01`. Its LCD and bezel keys need WinUSB on the separate `USB\VID_046D&PID_C629&MI_00` child. The current [standalone installer](installer-plan.md) runs a guided step that selects Windows' signed inbox WinUSB class driver for only that display child. Binding and rollback passed on the Windows 11 development PC; Windows 10 and clean-machine checks remain in the [installer test checklist](installer-test-checklist.md).

## Automatic setup

1. Connect one SpacePilot Pro. The interactive installer runs LCD setup before its Finish page. To run it later, choose **Set up LCD** when the app shows **LCD: Unavailable**, or use **Start → OpenSPMouse → Configure SpacePilot Pro LCD**.
2. The helper checks the exact `MI_00` hardware ID and both Microsoft HID `MI_01` children. Approve its confirmation and Windows administrator prompt. It records the previous display binding, selects the inbox WinUSB class driver, adds OpenSPMouse's display interface GUID, and restarts the display child. No PowerShell typing or Zadig device selection is needed.
3. If the helper says a Windows restart or USB reconnect is needed, complete that step before opening OpenSPMouse. Check **Input: Connected**, **LCD: Connected**, and the physical **LCD Apps** chooser. A different USB port may create a new display-device instance that needs this setup again. Input can remain connected while the LCD says Unavailable; use **Set up LCD** for the new port.

If Windows has no suitable inbox class model or rejects the change, the helper reports the failure without targeting another interface. Use the **LCD setup manual fallback** shortcut only then. Its bundled, Akeo-signed Zadig 2.9 tool includes matching GPL source. In Zadig, choose **Options → List All Devices**, select **SpacePilot PRO LCM (Interface 0)**, verify USB ID `046D:C629:00`, choose **WinUSB**, and click Install/Replace Driver. Zadig generates a locally signed package and adds its certificate to Windows trust stores. Never select the composite parent or `MI_01`.

If `MI_00` already uses WinUSB and OpenSPMouse reports the LCD connected, no driver change is needed. A pre-existing WinUSB binding without a registered interface GUID is left alone; the helper explains that it may not be usable by OpenSPMouse.

## Restore the display binding

The interactive app uninstaller offers LCD cleanup, or choose **Start → OpenSPMouse → Restore SpacePilot Pro LCD driver** before uninstalling. After confirmation and Windows elevation, the helper can remove only an OpenSPMouse-owned inbox binding from the exact `MI_00` child. It leaves Windows' shared `winusb.inf` and `MI_01` HID intact. It can also remove a Zadig package only when its INF matches `MI_00` alone and no other installed device uses it. A Microsoft WinUSB binding present before OpenSPMouse setup is kept.

Reconnect the device after cleanup so Windows can select a saved vendor LCD driver. If necessary, reinstall your saved 3DxWare package. If cleanup requires a Windows restart, restart and rerun the uninstaller. Back up your profiles before choosing to delete them in the app uninstaller.

The [installer plan](installer-plan.md) tracks Windows 10 and clean-machine validation. [Microsoft's WinUSB instructions](https://learn.microsoft.com/en-us/windows-hardware/drivers/usbcon/winusb-installation) describe the inbox class driver and interface GUID used by the helper.
