// Sends only a yes/no keyboard-focus state. No document content or URL leaves
// this page. A deliberate click inside a large graphics canvas arms motion;
// switching focus or clicking elsewhere disarms it.
let graphicsArmed = false;
let lastReady = false;

function editingField(element) {
  if (!element) return false;
  const tag = element.tagName?.toUpperCase();
  return tag === "INPUT" || tag === "TEXTAREA" || tag === "SELECT" ||
    tag === "IFRAME" || element.isContentEditable === true ||
    !!element.closest?.('[contenteditable="true"], [role="textbox"]');
}

function editingFocus() {
  let element = document.activeElement;
  for (let depth = 0; depth < 8 && element; depth++) {
    if (editingField(element)) return true;
    const nested = element.shadowRoot?.activeElement;
    if (!nested || nested === element) break;
    element = nested;
  }
  return false;
}

function keyboardReady() {
  return graphicsArmed && document.visibilityState === "visible" &&
    document.hasFocus() &&
    !editingFocus();
}

function notifyIfChanged() {
  const ready = keyboardReady();
  if (ready === lastReady) return;
  lastReady = ready;
  void chrome.runtime.sendMessage({ type: "keyboardFocusChanged" }).catch(() => {});
}

document.addEventListener("pointerdown", event => {
  const hitPath = typeof event.composedPath === "function"
    ? event.composedPath() : [event.target];
  graphicsArmed = [...document.querySelectorAll("canvas")].some(canvas => {
    const bounds = canvas.getBoundingClientRect();
    return hitPath.includes(canvas) &&
      bounds.width >= 200 && bounds.height >= 150 &&
      event.clientX >= bounds.left && event.clientX <= bounds.right &&
      event.clientY >= bounds.top && event.clientY <= bounds.bottom;
  });
  notifyIfChanged();
}, true);
document.addEventListener("contextmenu", () => {
  graphicsArmed = false;
  notifyIfChanged();
}, true);
document.addEventListener("focusin", () => {
  if (editingFocus()) graphicsArmed = false;
  notifyIfChanged();
}, true);
window.addEventListener("blur", () => {
  graphicsArmed = false;
  notifyIfChanged();
}, true);
window.addEventListener("focus", notifyIfChanged, true);
document.addEventListener("visibilitychange", () => {
  if (document.visibilityState !== "visible") graphicsArmed = false;
  notifyIfChanged();
}, true);
window.addEventListener("pagehide", () => {
  graphicsArmed = false;
  notifyIfChanged();
}, true);
chrome.runtime.onMessage.addListener((message, _sender, respond) => {
  if (message?.type !== "keyboardFocusProbe") return;
  respond({ keyboardReady: keyboardReady() });
});
