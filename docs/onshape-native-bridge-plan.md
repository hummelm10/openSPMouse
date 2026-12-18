# Onshape native navigation research plan

**Status:** Research only. A separate private Onshape research repository contains an offline motion-ingress parser, same-user pipe receiver, foreground gate, and loopback TLS mock at `a39a1a0`; its 17 tests and Windows CI pass. The core source contains a matching pipe sender, dormant unless explicitly launched with `--research-onshape-native-ipc`; its 365-test solution passes locally. Neither component connects to Onshape, implements the browser protocol, installs a certificate, or ships as an Onshape service. No compatible service, protocol capture, or release exists. The user chose to leave the [vendor inquiry](onshape-integration-inquiry.md) unsent.

## Why this path exists

[3Dconnexion identifies `3DxNLServer` as a Windows driver component](https://3dconnexion.com/uk/support/faq/which-components-are-included-in-the-driver/) and says its driver communicates with browser JavaScript over a [local secure WebSocket](https://3dconnexion.com/uk/support/faq/certification-practice-statement/). [Onshape lists native SpaceMouse navigation](https://3dconnexion.com/us/applications/ptc-onshape/). Independent Linux projects report that a replacement local service can interoperate with the browser client, but their protocol was reverse-engineered and is not an official Onshape interface. That evidence makes an independently written Windows service technically plausible; it does not establish permission or stable compatibility. [Recent 3Dconnexion release notes](https://3dconnexion.com/gr/wp-content/uploads/2026/01/Release_Notes-Windows-20260116.pdf) also describe a WAMP version change.

Onshape may connect to a compatible service without the OpenSPMouse Chrome extension: an [Onshape forum reply](https://forum.onshape.com/discussion/12231/3d-connexion-problems-with-onshape) tells users to start `3DxNLServer` and refresh the browser. This does not prove the service can identify which Onshape tab is foreground. Keep the verified browser signal for LCD pages and action routing, and test whether any native focus property is reliable before considering an extension-free motion install.

## Isolation and implementation boundary

- Keep any compatible local service and installer in a separate **private** `openSPMouse-onshape` repository. The core repository keeps its independent HID input, profiles, and browser identity extension. A personal build could combine the two checked-out commits, as with the separate Fusion add-in.
- Write a protocol observation record and implementation specification before coding. Implement original code from that specification. Do not copy vendor SDK, driver, browser client, third-party bridge source, artwork, certificates, or captured private data into either repository.
- Use a versioned local IPC boundary from the core to the service for normalized motion and active-target state. The service must not read the HID device directly or compete with the core. An Onshape disconnect must not stop Fusion, MitCad, SolidCraft, or the LCD applets.
- Keep the service off by default until a disposable-document test validates the exact installed browser and Onshape version. The extension alone and preview.15 do not provide cap navigation; preview.16's limited keyboard fallback does not provide full six-axis motion.

## Security and user workflow requirements

- Bind only to loopback; accept only the intended Onshape origin, validate the WebSocket handshake, and set message-size and rate limits. Do not expose raw device data to another website. See [OWASP WebSocket guidance](https://cheatsheetseries.owasp.org/cheatsheets/WebSocket_Security_Cheat_Sheet.html).
- Generate a unique TLS key and certificate for each installation. Explain browser trust prompts, store the private key with per-user access, and remove only the app-owned certificate thumbprint on uninstall. Never ship a shared private key.
- Detect if 3DxWare or another service owns the endpoint, and stop with a clear status instead of taking over its port. Gate output on the existing verified foreground Onshape tab and send zero motion immediately on focus loss, app exit, browser disconnect, or USB disconnect.
- Account for [Chrome's local-network access controls](https://developer.chrome.com/docs/modern-web-guidance/guides/security/local-network-access) and test Chrome and Edge separately. The installer must not modify browser policies or silently install an extension.
- Make installation and rollback explicit and reversible. No PowerShell typing, copied third-party binaries, or changes to the SpacePilot HID `MI_01` or LCD `MI_00` bindings should be required by this optional integration.

## Validation gates

1. Prove transport and handshake with an offline mock browser client and fixtures. Test malformed frames, unexpected origins, certificate changes, port conflicts, and protocol-version mismatch without Onshape running.
2. In a disposable Onshape Part Studio and Assembly, verify every cap axis, mixed-axis motion, speed/invert/mode controls, stop-at-rest, long sustained use, and no ordinary-mouse movement or unintended clicks. Confirm the view responds once, smoothly, with no 3DxWare service running.
3. Check another Chrome window, another profile, a non-Onshape tab, and a non-browser app. Only the verified focused document may receive motion. Confirm clean recovery after extension, host, browser, desktop app, and USB restarts.
4. Test separate install, upgrade, and uninstall on Windows 11 and Windows 10 x64, including certificate and browser trust cleanup. Preserve the core app and its other CAD integrations during optional bridge removal.
5. Review [Onshape's terms](https://www.onshape.com/en/legal/terms-of-use), 3Dconnexion's applicable SDK/driver terms, the independent implementation record, and distribution rights before publishing or bundling the service. The current user has declined sending the prepared inquiry, so this remains an unresolved release gate.
