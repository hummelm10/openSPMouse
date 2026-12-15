# Fusion completion checks

Check one physical behavior at a time on the attached SpacePilot Pro. The
current Windows 11 candidate uses core app code through the LCD reconnect
resynchronization change, private Fusion add-in code at `ee90142`, and saved
profile schema 8 at 100% brightness. The
legacy 3DxWare and Logitech LCD suite were removed from this test computer.

| Check | Result |
| --- | --- |
| Enlarged hold labels/icons readable on the physical LCD | Passed: user confirmed Fusion Solid page text and icons are readable |
| Device unplug/replug while Fusion is open | Passed on repeated reconnects: Input and LCD returned to Connected, Fusion motion was smooth immediately, and the LCD page corrected itself within two seconds without a button press. A one-time delayed full-frame resend addresses an occasional split first image. |
| Repeat Sketch entry/exit, page change, actions, and motion | Pending |
| Remaining visible Design tabs | Pending by tab |
| Sustained Fusion session with no duplicate motion or hang | Pending with current candidate |
| Exact private bundle from both committed source versions | Pending |

## Toolbar page coverage

The local toolbar capture listed seven visible tabs: Solid, Surface, Mesh,
Sheet Metal, Plastic, Manage, and Utilities. Nine other tabs were hidden or
conditional. All seeded tool IDs and icons were checked against the captured
catalog; that check does not establish whether a command runs in a live tab.

| Page | Live result so far |
| --- | --- |
| Solid | All five taps and all five holds started once; page and icons matched |
| Sketch | All five taps, plus 3-Point Arc and Trim holds, worked; page changed on entry/exit |
| Surface | Ruled and Offset holds worked; page changed on tab switch |
| Mesh | Page changed on tab switch; commands pending |
| Sheet Metal, Plastic, Manage, Utilities | Commands and pages pending |
| Form, Assembly, PCB, Package, Base Feature Solid/Surface, Sketch tab, Position, Direct Mesh Editing | Hidden or conditional at capture; live behavior unverified |

Record unavailable tabs as unverified rather than treating catalog presence as
a live pass. After the physical checks, rebuild the private personal bundle,
record both repository commit IDs and hashes, and test that exact installed
copy. Windows 10 hardware and the final signed WinUSB installer are separate
release checks.
