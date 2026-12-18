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
  try {
    await chrome.storage.local.set({ [KEYBOARD_MOTION_KEY]: enabled });
    await chrome.runtime.sendMessage({ type: "keyboardMotionChanged", enabled });
    status.textContent = enabled
      ? "Experimental keyboard navigation enabled for this browser profile."
      : "Experimental keyboard navigation disabled.";
  } catch {
    keyboardMotion.checked = !enabled;
    status.textContent = "Could not save keyboard navigation setting.";
  } finally {
    keyboardMotion.disabled = false;
  }
});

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
