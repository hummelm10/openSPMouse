const pageSelect = document.getElementById("page");
const saveButton = document.getElementById("save");
const status = document.getElementById("status");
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

void loadPage();
