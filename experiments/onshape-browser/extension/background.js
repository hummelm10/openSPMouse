// Experimental tab identity and user-saved page type. The focus script sends
// only a keyboard-ready boolean; no page content or camera data is read.
importScripts("identity.js");
const HOST_NAME = "com.openspmouse.browser_target";
const ONSHAPE_ORIGIN = "https://cad.onshape.com";
const HEARTBEAT_MS = 1500;
const RETRY_MS = 5000;
const KEYBOARD_MOTION_KEY = "onshapeKeyboardMotionEnabled";

let nativePort = null;
let heartbeat = null;
let retry = null;
let confirmation = null;
let snapshotVersion = 0;
let keyboardMotionEnabled = false;
let keyboardPreferenceVersion = 0;

function isOnshapeDocument(url) {
  return OnshapeIdentity.elementKey(url) !== null;
}

async function reportFocusedTab() {
  if (!nativePort) connectHost();
  const version = ++snapshotVersion;
  let message = { version: 2, active: false, browserWindowId: 0 };
  try {
    const browserWindow = await chrome.windows.getLastFocused({
      windowTypes: ["normal"]
    });
    if (Number.isInteger(browserWindow?.id) && browserWindow.id > 0) {
      message.browserWindowId = browserWindow.id;
    }
    if (browserWindow?.focused) {
      const tabs = await chrome.tabs.query({
        active: true,
        windowId: browserWindow.id
      });
      const url = tabs[0]?.url;
      const elementKey = OnshapeIdentity.elementKey(url);
      if (elementKey) {
        const saved = await chrome.storage.local.get(elementKey);
        const page = saved[elementKey];
        let keyboardReady = false;
        if (keyboardMotionEnabled && Number.isInteger(tabs[0]?.id) &&
            (page === "part-studio" || page === "assembly")) {
          try {
            const focus = await chrome.tabs.sendMessage(tabs[0].id,
              { type: "keyboardFocusProbe" });
            keyboardReady = focus?.keyboardReady === true;
          } catch {
            // A page opened before extension reload has no focus script.
          }
        }
        // Keep document IDs and queries inside the extension.
        message = {
          version: 2,
          active: true,
          origin: ONSHAPE_ORIGIN,
          browserWindowId: browserWindow.id,
          ...(OnshapeIdentity.validPage(page) ? { page } : {}),
          ...(keyboardReady ? { keyboardReady: true } : {})
        };
      }
    }
  } catch {
    // A closed window or revoked permission is an inactive signal.
  }
  if (version === snapshotVersion && nativePort) {
    try {
      nativePort.postMessage(message);
    } catch {
      // The disconnect handler retries the native connection.
    }
  }
}

function invalidateFocusedTab() {
  // Clear the desktop's previous target before an asynchronous browser lookup.
  // A tab switch in the same Chrome window would otherwise leave the old
  // Onshape signal live until the lookup resolves or its heartbeat expires.
  ++snapshotVersion;
  if (!nativePort) return;
  try {
    nativePort.postMessage({ version: 2, active: false, browserWindowId: 0 });
  } catch {
    // The native connection's disconnect handler retries it.
  }
}

function reportAfterTabChange() {
  invalidateFocusedTab();
  void reportFocusedTab();
  if (confirmation) clearTimeout(confirmation);
  confirmation = setTimeout(() => {
    confirmation = null;
    void reportFocusedTab();
  }, 350);
}

function connectHost() {
  if (nativePort) return;
  if (retry) {
    clearTimeout(retry);
    retry = null;
  }
  try {
    const port = chrome.runtime.connectNative(HOST_NAME);
    nativePort = port;
    port.onMessage.addListener(() => {
      // The native host acknowledges delivery without returning page data.
    });
    port.onDisconnect.addListener(() => {
      if (nativePort !== port) return;
      nativePort = null;
      if (heartbeat) clearInterval(heartbeat);
      heartbeat = null;
      if (!retry) retry = setTimeout(connectHost, RETRY_MS);
    });
    heartbeat = setInterval(reportFocusedTab, HEARTBEAT_MS);
    reportAfterTabChange();
  } catch {
    if (!retry) retry = setTimeout(connectHost, RETRY_MS);
  }
}

chrome.tabs.onActivated.addListener(reportAfterTabChange);
chrome.tabs.onUpdated.addListener((_tabId, changeInfo, tab) => {
  // Background-tab titles and favicons can update frequently. A focused
  // document navigation is the only update that needs to revoke ownership.
  if (tab?.active && (changeInfo?.url || changeInfo?.status === "loading"))
    reportAfterTabChange();
});
chrome.tabs.onRemoved.addListener(reportAfterTabChange);
chrome.windows.onFocusChanged.addListener(reportAfterTabChange);
chrome.runtime.onMessage.addListener(message => {
  if (message?.type === "savedPageChanged") reportAfterTabChange();
  if (message?.type === "keyboardMotionChanged") {
    ++keyboardPreferenceVersion;
    keyboardMotionEnabled = message.enabled === true;
    reportAfterTabChange();
  }
  // Revoke a prior keyboard-ready signal before the asynchronous focus probe.
  if (message?.type === "keyboardFocusChanged" && keyboardMotionEnabled)
    reportAfterTabChange();
});
chrome.storage.onChanged.addListener((changes, area) => {
  if (area === "local" &&
      changes[KEYBOARD_MOTION_KEY]?.newValue !== true &&
      Object.hasOwn(changes, KEYBOARD_MOTION_KEY)) {
    ++keyboardPreferenceVersion;
    keyboardMotionEnabled = false;
    reportAfterTabChange();
  }
});
chrome.runtime.onStartup.addListener(connectHost);
chrome.runtime.onInstalled.addListener(connectHost);
connectHost();
const loadedPreferenceVersion = keyboardPreferenceVersion;
void chrome.storage.local.get(KEYBOARD_MOTION_KEY).then(saved => {
  if (loadedPreferenceVersion === keyboardPreferenceVersion &&
      saved[KEYBOARD_MOTION_KEY] === true && !keyboardMotionEnabled) {
    keyboardMotionEnabled = true;
    reportAfterTabChange();
  }
}).catch(() => {});
