# Fusion completion checks

Check one physical behavior at a time on the attached SpacePilot Pro. The
current Windows 11 candidate uses core app code at `c0424f0`, private Fusion
add-in code at `2ec7573`, and saved
profile schema 8 at 100% brightness. The
legacy 3DxWare and Logitech LCD suite were removed from this test computer.

| Check | Result |
| --- | --- |
| Enlarged hold labels/icons readable on the physical LCD | Passed: user confirmed Fusion Solid page text and icons are readable |
| Device unplug/replug while Fusion is open | Passed on repeated reconnects: Input and LCD returned to Connected, Fusion motion was smooth immediately, and the LCD page corrected itself within two seconds without a button press. A one-time delayed full-frame resend addresses an occasional split first image. |
| Add-in stop/start while Fusion is open | Passed: cap motion stopped with the add-in, then resumed smoothly once after a manual run; Fusion stayed responsive. |
| Repeat Sketch entry/exit, page change, actions, and motion | Passed twice: Solid and Sketch LCD pages switched promptly, a numbered Sketch tool started once each cycle, and cap motion stayed smooth afterward. |
| Seven tabs visible in ordinary Design | Passed: Solid, Surface, Mesh, Sheet Metal, Plastic, Manage, and Utilities; see per-page results below |
| Fusion command-result feedback | Core and add-in automated tests passed. After reload, Solid F2 opened Extrude once and the desktop reported “Fusion command started”; Fusion stayed responsive. A live unavailable result remains to be checked. |
| Motion-mode state persistence | Passed for Fusion Dominant: the LCD indicator and saved per-app profile changed together on each press, then returned to the user's original off setting. Pan/Zoom and Rotation use the same save path. |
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
| Surface | All five taps and all five holds started the listed tools once, matched the LCD labels/icons, and left Fusion responsive. Page changed on tab switch. |
| Mesh | Passed: the page changed on tab switch and all five taps and five holds matched their LCD labels/icons and worked once with a disposable mesh body. Fusion stayed responsive. |
| Sheet Metal | Passed: page changed, all five taps and five holds opened their listed tools once and matched the LCD icons, and Flange produced a disposable sheet-metal body. Fusion stayed responsive. |
| Plastic | Passed: page changed; all five taps and five holds matched their LCD icons and started once with a simple solid body. Fusion stayed responsive. |
| Manage | Passed for assigned defaults: F1 Bill of Materials and all five generic holds worked once and matched the LCD icons. F2–F5 taps are intentionally unassigned. Fusion stayed responsive. |
| Utilities | Passed: page changed and all five taps and five holds matched their LCD labels/icons and worked once. Fusion stayed responsive. |
| Form | Passed: the opt-in probe observed `TSplineEnvironment`/`FormTab`; the exact-match fix switched the LCD to Form, all five taps and five holds worked once with matching icons, and exiting Form restored the normal Design page and smooth single motion. |
| Base Feature Solid | Passed: page changed while editing a base feature; all five taps and five holds matched and started once with Fusion responsive. |
| Base Feature Surface | Passed: page changed and all five taps and five holds matched and started once; exiting the base feature restored the ordinary Design page and smooth single motion. |
| Direct Mesh Editing | Passed: the opt-in probe observed `ParaMeshEnvironment`/`ParaMeshBaseFeatureTab`; after the exact-match fix, the LCD showed Direct Mesh Editing, all five taps and five holds worked with matching icons, and exit restored the ordinary Mesh page and smooth single motion. |
| Assembly | A disposable Assembly design exposed `FusionSolidEnvironment`/`AssemblyTab` and its LCD page. Five taps and F1 hold New Component started once; two test components are ready for remaining holds. |
| Position, PCB, Package | Hidden or conditional at capture; live behavior unverified. Sketch contextual editing was tested separately. |

Record unavailable tabs as unverified rather than treating catalog presence as
a live pass. After the physical checks, rebuild the private personal bundle,
record both repository commit IDs and hashes, and test that exact installed
copy. Windows 10 hardware and the final signed WinUSB installer are separate
release checks.
