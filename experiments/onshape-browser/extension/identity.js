// The document and element IDs are used only as keys in Chrome local storage.
// No identifier or page URL is sent to the native host.
const OnshapeIdentity = (() => {
  const origin = "https://cad.onshape.com";
  const prefix = "onshape-page:";
  const id = value => /^[0-9a-f]{24}$/i.test(value ?? "");

  function elementKey(url) {
    if (typeof url !== "string") return null;
    try {
      const parsed = new URL(url);
      const parts = parsed.pathname.split("/").filter(Boolean);
      if (parsed.origin !== origin || parts[0] !== "documents" ||
          !id(parts[1]) || !["w", "v", "m"].includes(parts[2]) ||
          !id(parts[3]) || parts[4] !== "e" || !id(parts[5]))
        return null;
      return prefix + parts[1].toLowerCase() + ":" + parts[5].toLowerCase();
    } catch {
      return null;
    }
  }

  function validPage(page) {
    return ["part-studio", "assembly", "drawing"].includes(page);
  }

  return { elementKey, validPage };
})();
