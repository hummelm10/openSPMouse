const pageSelect = document.getElementById("page");
const saveButton = document.getElementById("save");
const keyboardMotion = document.getElementById("keyboardMotion");
const status = document.getElementById("status");
const KEYBOARD_MOTION_KEY = "onshapeKeyboardMotionEnabled";
let currentElementKey = null;

async function loadPage() {
  try {
    const [tab] = await chrome.tabs.query({ active: true, currentWindow: true });
    currentElementKey = OnshapeIdentity.elementKey(tab?.url);
    if (!currentElementKey) {
      status.textContent = "Open a Part Studio, Assembly, or Drawing in Onshape first.";
      return;
    }
    const saved = await chrome.storage.local.get(currentElementKey);
    pageSelect.value = OnshapeIdentity.validPage(saved[currentElementKey])
      ? saved[currentElementKey] : "";
    pageSelect.disabled = false;
    saveButton.disabled = false;
    status.textContent = pageSelect.value ? "Saved page loaded." : "No page saved for this tab.";
  } catch {
    status.textContent = "Could not read the current browser tab.";
  }
}

saveButton.addEventListener("click", async () => {
  if (!currentElementKey) return;
  const page = pageSelect.value;
  if (page && !OnshapeIdentity.validPage(page)) return;
  saveButton.disabled = true;
  try {
    if (page) await chrome.storage.local.set({ [currentElementKey]: page });
    else await chrome.storage.local.remove(currentElementKey);
    await chrome.runtime.sendMessage({ type: "savedPageChanged" });
    status.textContent = page ? "Page saved for this tab." : "Desktop manual page restored.";
  } catch {
    status.textContent = "Could not save the page. Please try again.";
  } finally {
    saveButton.disabled = false;
  }
});

keyboardMotion.addEventListener("change", async () => {
  const enabled = keyboardMotion.checked === true;
  keyboardMotion.disabled = true;
  if (enabled) {
    try {
      await chrome.storage.local.set({ [KEYBOARD_MOTION_KEY]: true });
      await chrome.runtime.sendMessage({ type: "keyboardMotionChanged", enabled: true });
      status.textContent = "Experimental keyboard navigation enabled for this browser profile.";
    } catch {
      const cleared = await clearKeyboardMotionPreference();
      try {
        await chrome.runtime.sendMessage({ type: "keyboardMotionChanged", enabled: false });
      } catch { /* Storage false also revokes the background permission. */ }
      keyboardMotion.checked = !cleared;
      status.textContent = cleared
        ? "Could not enable keyboard navigation; it remains off."
        : "Could not verify keyboard navigation is off. Retry or disable the extension.";
    }
  } else {
    const cleared = await clearKeyboardMotionPreference();
    try {
      await chrome.runtime.sendMessage({ type: "keyboardMotionChanged", enabled: false });
    } catch { /* Storage false also revokes the background permission. */ }
    keyboardMotion.checked = !cleared;
    status.textContent = cleared
      ? "Experimental keyboard navigation disabled."
      : "Could not save the disabled setting. Retry or disable the extension.";
  }
  keyboardMotion.disabled = false;
});

async function clearKeyboardMotionPreference() {
  try {
    await chrome.storage.local.set({ [KEYBOARD_MOTION_KEY]: false });
    return true;
  } catch {
    try {
      await chrome.storage.local.remove(KEYBOARD_MOTION_KEY);
      return true;
    } catch {
      // Keep the checkbox on if persistence could still contain true.
      return false;
    }
  }
}

async function loadKeyboardMotion() {
  try {
    const saved = await chrome.storage.local.get(KEYBOARD_MOTION_KEY);
    keyboardMotion.checked = saved[KEYBOARD_MOTION_KEY] === true;
    keyboardMotion.disabled = false;
  } catch {
    status.textContent = "Could not load keyboard navigation setting.";
  }
}

void loadPage();
void loadKeyboardMotion();
