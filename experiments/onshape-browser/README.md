# Experimental Onshape browser identity

This prototype reports whether the focused Chrome or Edge tab has an Onshape
document open at `https://cad.onshape.com`. Its toolbar popup also lets you save
whether each document element is a Part Studio, Assembly, or Drawing. Returning
to that element restores its LCD page. The dashboard and unrelated tabs produce
an inactive signal. It does not read document contents, modify Onshape's page
scripts, or control its camera directly. A new opt-in desktop experiment can turn
cap motion into Onshape's documented keyboard navigation in a saved Part Studio
or Assembly. That fallback selects one axis at a time and cannot roll the view
or provide simultaneous six-axis navigation. It is **not** part of the
OpenSPMouse installer or a released Onshape integration.

The Manifest V3 extension has `nativeMessaging`, `storage`, and the narrow
`https://cad.onshape.com/*` host permission. It first sends an inactive
signal on tab/window changes so the previous target is revoked before the
new asynchronous lookup; it confirms a new active signal after 350 ms and sends a 1.5-second
heartbeat while connected. The desktop requires two matching reports before
activating a website profile. Full tab URLs, including document IDs and query
values, stay inside the extension. The popup stores a page choice under each
document-element ID in Chrome/Edge local extension storage; the native host
receives only the canonical site origin and a page enum (`part-studio`,
`assembly`, or `drawing`). If no page is saved, the desktop's manually selected
page applies. Other sites produce an inactive signal without
sending their URLs. Chrome/Edge launches the
.NET native host through [native messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging).
The host validates the caller against a local exact extension-origin list,
checks the exact origin string, samples the current foreground Chrome/Edge
window through Windows, and forwards a compact report to a same-user named-pipe
listener. Chrome and Edge pass `--parent-window=0` to native hosts launched by
a Manifest V3 service worker, so that argument cannot identify the browser
window. The extension includes its internal browser-window ID as a second
stability signal. The host clears its last known browser window when focus or
tab identity changes. The desktop must independently check the sampled HWND,
browser process, window ID continuity, origin, and heartbeat age. The internal
browser-window ID has no public Windows HWND mapping and is only an advisory
signal; a live test is still required.

The extension also loads a minimal content script on the exact Onshape origin.
It reports a **boolean only** after the user clicks a large graphics canvas;
clicking outside the canvas, switching tabs, focusing a text field (including
inside a shadow root), or focusing browser controls disarms keyboard navigation.
The script reads no model data, field contents, or URL. The desktop requires a
confirmed saved Part Studio or Assembly page and a keyboard-ready signal no
older than two seconds before each pulse. The fallback remains off by default
in the Onshape profile's Motion tab **and** in the extension popup. The popup's
browser-side switch also defaults to off. While it is off, the extension omits
`keyboardReady` and ignores focus-change events, so an older installed native
host continues to receive its original page reports without LCD flashes. Turn
the popup switch off before returning to an older installed build.

## IPC contract

The host connects to `OpenSPMouse.BrowserTarget.v2` and writes one
newline-terminated UTF-8 JSON object per connection, capped at 4 KiB:

```json
{"version":2,"active":true,"origin":"https://cad.onshape.com","foregroundWindow":123456,"browserWindowId":42,"browser":"chrome.exe","page":"assembly","keyboardReady":true}
```

The `page` property is omitted when this element has no saved choice, and older
extension/host builds omit it too. The desktop then uses its manual page. An
optional `keyboardReady:true` is sent only for a saved Part Studio or Assembly
after a graphics click; absent or false means motion is suspended. A focus
change first revokes the old permission before an asynchronous new report.
inactive report uses `active:false` and `origin:null`, retaining the last
valid HWND and browser-window ID so the desktop can clear that target. The
numeric Windows handle and browser name come from Windows, not a page script.
The pipe receiver must use a same-user ACL and treat this as a hint that expires
quickly, not as authority to run arbitrary Onshape commands.

## Developer-only setup

Build the host with:

```powershell
dotnet publish host/OnshapeBrowserHost.csproj -c Release -r win-x64 --self-contained true
```

Load `extension/` as an unpacked extension
in Chrome or Edge developer mode, and note its extension ID. After opening a
disposable Onshape document, use the extension's toolbar button to choose and
save the page type for each Part Studio, Assembly, or Drawing tab. Choosing
**Use desktop manual page** clears that tab's saved choice. Reload the extension
after changing its source files and refresh the Onshape tabs so the focus script
is injected. Click a model graphics canvas to arm the opt-in keyboard fallback;
typing in a field, changing tabs, or using the browser address bar disarms it.
Enable the experimental switch in both the extension popup and the desktop
Onshape Motion tab only while testing the matching source-built app and host.
Copy
`host/host-config.example.json` to `host-config.json` beside the published
host EXE, replacing the sample ID with that exact ID. Likewise copy
`host/native-host-manifest.example.json` to a local JSON file and set its
`path` and `allowed_origins` to the published EXE and exact extension ID.
Register that manifest path under the per-user
`Software\Google\Chrome\NativeMessagingHosts\com.openspmouse.browser_target`
or `Software\Microsoft\Edge\NativeMessagingHosts\com.openspmouse.browser_target`
registry key, respectively. This experiment does not change the registry or
install an extension by itself.

The host intentionally refuses to start without a local allowlist. Chrome and
Edge may assign different IDs to the same unpacked extension; allowlist each
one explicitly. Do not use a wildcard origin. Run
`dotnet test tests/OnshapeBrowserHost.Tests.csproj` to check host protocol and
caller validation, then `node --test tests/background.test.cjs` for the
extension's document filter, page privacy, and focus snapshots. The desktop source contains a
matching listener. An unpacked Chrome 159 test on Windows 11 confirmed active
and inactive signals, two-window LCD profile switching, and a faster handoff
after the 350 ms confirmation. The [verification log](../../docs/onshape-verification.md)
records the exact scope. This prototype does not ship in the installer.

Browser API references: [Chrome native messaging](https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging),
[Chrome tabs and site permissions](https://developer.chrome.com/docs/extensions/reference/api/tabs),
[Edge native messaging](https://learn.microsoft.com/en-us/microsoft-edge/extensions/developer-guide/native-messaging),
and [Onshape's document URL structure](https://onshape-public.github.io/docs/api-intro/).
