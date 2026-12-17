# Fusion completion checks

Check one physical behavior at a time on the attached SpacePilot Pro. The
Windows 11 checks below used development builds; source has since advanced.
Repeat the deferred checks against a final installed core/Fusion version pair
and record both source commits and installer hashes. The legacy 3DxWare and
Logitech LCD suite were removed from this test computer.

| Check | Result |
| --- | --- |
| Enlarged hold labels/icons readable on the physical LCD | Passed: user confirmed Fusion Solid page text and icons are readable |
| Device unplug/replug while Fusion is open | Passed on repeated reconnects: Input and LCD returned to Connected, Fusion motion was smooth immediately, and the LCD page corrected itself within two seconds without a button press. A one-time delayed full-frame resend addresses an occasional split first image. |
| Add-in stop/start while Fusion is open | Passed: cap motion stopped with the add-in, then resumed smoothly once after a manual run; Fusion stayed responsive. |
| Repeat Sketch entry/exit, page change, actions, and motion | Passed twice: Solid and Sketch LCD pages switched promptly, a numbered Sketch tool started once each cycle, and cap motion stayed smooth afterward. |
| Seven tabs visible in ordinary Design | Passed: Solid, Surface, Mesh, Sheet Metal, Plastic, Manage, and Utilities; see per-page results below |
| Fusion command-result feedback | Core and add-in automated tests passed. After reload, Solid F2 opened Extrude once and the desktop reported “Fusion command started”; Fusion stayed responsive. A live unavailable result remains to be checked. |
| Motion-mode state persistence | Passed for Fusion Dominant: the LCD indicator and saved per-app profile changed together on each press, then returned to the user's original off setting. Pan/Zoom and Rotation use the same save path. |
| Sustained Fusion session with no duplicate motion or hang | Deferred final-release check with current candidate |
| Installed core/Fusion version pair and source hashes | Pending; verify the separate installers together |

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
| Assembly | Passed: a disposable Assembly design exposed `FusionSolidEnvironment`/`AssemblyTab`; all five taps and five holds matched and started once with two test components. Fusion stayed responsive. |
| Position | Native-command pass through Fusion's local MCP server: in a new unsaved test document, an API-created component was moved and captured as `Position1`; selecting that snapshot and running Fusion's `SnapshotActivate` entered `FusionSolidEnvironment`/`EditSnapshotTab`. The running add-in's context probe observed the same tab. All five tap and five hold command IDs started in this context; each was canceled without changing the test design. `SnapshotEditAccept` returned to Solid. Physical LCD output and numbered-key actions remain unverified. |
| 3D PCB | Native-command pass in a disposable independent PCB: its actual workspace/tab were `PCB3DEnvironment`/`PCB3DTab`. The installed add-in reported that context, the desktop preview showed the dedicated 3D PCB page, and all ten mapped command IDs started. Edit Board Outline entered `PCBSketchTab` and returned after Finish Sketch; Create PCB Sketch waited for a plane and was canceled with Esc; Link to 2D PCB opened the expected picker and was canceled. Other commands were canceled from their palettes. Input and LCD were connected. Physical numbered-key presses and the LCD image remain unverified. |
| Package | Native-command pass in an unsaved disposable Electronics library and Package document: `NewElectronLbrDocumentCommand` followed by `Package3DCreateCmd` opened `Package3DEnvironment`/`Package3DTab` without saving a cloud library. The installed add-in reported that context, the desktop preview showed Package, and all eight assigned tap/hold command IDs started and were canceled. Physical numbered-key presses and the LCD image remain unverified. |

Record unavailable tabs as unverified rather than treating catalog presence as
a live pass. The remaining physical Position, 3D PCB, Package, and button checks
are deferred during Onshape development, not marked as passed. Before final
release, verify the separately installed core and Fusion versions and their
source hashes together. Windows 10 hardware and the final signed installer are
separate release checks.

Fusion's [opt-in local MCP server](https://help.autodesk.com/cloudhelp/ENU/ADSKMCP-FusionDesktopMcp/files/ADSKMCP_FusionDesktopMcp_connecting_to_the_fusion_mcp_server_html.html)
at `http://127.0.0.1:27182/mcp` can create
disposable test documents, query context, and start native commands. Its script
tool will not run a normal script while a modal command dialog is open, so
automated command checks need a separate dialog-dismissal step. Do not run
these tests against a user's design. The Position, 3D PCB, and Package test
documents were all closed without saving.
