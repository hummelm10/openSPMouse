const assert = require('node:assert/strict');
const fs = require('node:fs');
const path = require('node:path');
const test = require('node:test');
const vm = require('node:vm');

const sourcePath = path.join(__dirname, '..', 'extension', 'background.js');
const source = fs.readFileSync(sourcePath, 'utf8');
const identitySource = fs.readFileSync(path.join(__dirname, '..', 'extension',
  'identity.js'), 'utf8');
const documentId = '0123456789abcdef01234567';
const workspaceId = 'abcdef0123456789abcdef01';
const elementId = '1234567890abcdef12345678';
const documentUrl = `https://cad.onshape.com/documents/${documentId}/w/${workspaceId}/e/${elementId}?private=1`;

function event() {
  const listeners = [];
  return {
    addListener(listener) { listeners.push(listener); },
    fire(...args) { for (const listener of listeners) listener(...args); }
  };
}

async function harness(options = {}) {
  const messages = [];
  const timers = new Map();
  let nextTimerId = 1;
  let windowValue = { id: 42, focused: true };
  let tabUrl = documentUrl;
  let keyboardReady = false;
  let resolveInitialPreference;
  const savedPages = new Map();
  const port = {
    onMessage: event(),
    onDisconnect: event(),
    postMessage(message) { messages.push(JSON.parse(JSON.stringify(message))); },
    disconnect() { this.onDisconnect.fire(); }
  };
  const chrome = {
    runtime: {
      connectNative(name) {
        assert.equal(name, 'com.openspmouse.browser_target');
        return port;
      },
      onStartup: event(),
      onInstalled: event(),
      onMessage: event()
    },
    tabs: {
      query: async ({ active, windowId }) => {
        assert.equal(active, true);
        assert.equal(windowId, windowValue.id);
        return [{ id: 7, url: tabUrl }];
      },
      sendMessage: async (_tabId, message) => {
        assert.equal(message.type, 'keyboardFocusProbe');
        return { keyboardReady };
      },
      onActivated: event(),
      onUpdated: event(),
      onRemoved: event()
    },
    windows: {
      getLastFocused: async () => windowValue,
      onFocusChanged: event(),
      WINDOW_ID_NONE: -1
    },
    storage: {
      onChanged: event(),
      local: {
        get(key) {
          if (key === 'onshapeKeyboardMotionEnabled' && options.deferPreference)
            return new Promise(resolve => { resolveInitialPreference = resolve; });
          return Promise.resolve({ [key]: savedPages.get(key) });
        },
        async set(values) {
          for (const [key, value] of Object.entries(values)) {
            savedPages.set(key, value);
            chrome.storage.onChanged.fire({ [key]: { newValue: value } }, 'local');
          }
        },
        async remove(key) { savedPages.delete(key); }
      }
    }
  };
  const context = vm.createContext({
    chrome,
    URL,
    importScripts: () => {},
    setInterval: () => 1,
    clearInterval: () => {},
    setTimeout: (callback, delay) => {
      const id = nextTimerId++;
      timers.set(id, { callback, delay });
      return id;
    },
    clearTimeout: id => { timers.delete(id); }
  });
  vm.runInContext(identitySource, context, { filename: 'identity.js' });
  vm.runInContext(source, context, { filename: sourcePath });
  await new Promise(resolve => setImmediate(resolve));
  messages.length = 0;
  return {
    chrome,
    messages,
    context,
    setWindow(value) { windowValue = value; },
    setTabUrl(value) { tabUrl = value; },
    setKeyboardReady(value) { keyboardReady = value; },
    resolveInitialPreference(value) {
      assert.ok(resolveInitialPreference);
      resolveInitialPreference({ onshapeKeyboardMotionEnabled: value });
    },
    setSavedPage(url, page) {
      context.candidateUrl = url;
      const key = vm.runInContext('OnshapeIdentity.elementKey(candidateUrl)', context);
      if (page) savedPages.set(key, page);
      else savedPages.delete(key);
    },
    report() { return vm.runInContext('reportFocusedTab()', context); },
    async changed() {
      chrome.windows.onFocusChanged.fire(42);
      await new Promise(resolve => setImmediate(resolve));
    },
    async confirm() {
      const scheduled = [...timers].find(([, timer]) => timer.delay === 350);
      assert.ok(scheduled, 'a short confirmation is scheduled');
      timers.delete(scheduled[0]);
      scheduled[1].callback();
      await new Promise(resolve => setImmediate(resolve));
    },
    accepts(url) {
      context.candidateUrl = url;
      return vm.runInContext('isOnshapeDocument(candidateUrl)', context);
    }
  };
}

test('accepts only a document element at the exact Onshape origin', async () => {
  const app = await harness();
  assert.equal(app.accepts(documentUrl), true);
  assert.equal(app.accepts('https://cad.onshape.com/documents'), false);
  assert.equal(app.accepts('https://cad.onshape.com/'), false);
  assert.equal(app.accepts(documentUrl.replace('/e/', '/x/')), false);
  assert.equal(app.accepts(documentUrl.replace('cad.onshape.com', 'cad.onshape.com.evil.test')), false);
  assert.equal(app.accepts(documentUrl.replace('https:', 'http:')), false);
  assert.equal(app.accepts('not a URL'), false);
});

test('window change sends a quick second report without waiting for heartbeat', async () => {
  const app = await harness();
  app.chrome.windows.onFocusChanged.fire(42);
  assert.deepEqual(app.messages, [{
    version: 2, active: false, browserWindowId: 0
  }], 'the previous target is revoked synchronously');
  await new Promise(resolve => setImmediate(resolve));
  assert.equal(app.messages.length, 2);
  await app.confirm();
  assert.equal(app.messages.length, 3);
  assert.deepEqual(app.messages[1], app.messages[2]);
  assert.equal(app.messages[1].browserWindowId, 42);
});

test('irrelevant tab updates do not revoke the active target', async () => {
  const app = await harness();
  app.chrome.tabs.onUpdated.fire(7, { title: 'Changed title' }, { active: true });
  app.chrome.tabs.onUpdated.fire(8, { url: 'https://example.com/' }, { active: false });
  assert.deepEqual(app.messages, []);

  app.chrome.tabs.onUpdated.fire(7, { status: 'loading' }, { active: true });
  assert.deepEqual(app.messages, [{
    version: 2, active: false, browserWindowId: 0
  }]);
  await new Promise(resolve => setImmediate(resolve));
  assert.equal(app.messages[1].active, true);
});

test('switching tabs in one window revokes Onshape before lookup completes', async () => {
  const app = await harness();
  let resolveOldTab;
  app.chrome.tabs.query = () => new Promise(resolve => {
    resolveOldTab = resolve;
  });
  const staleLookup = app.report();
  await new Promise(resolve => setImmediate(resolve));

  app.setTabUrl('https://example.com/');
  app.chrome.tabs.query = async () => [{ url: 'https://example.com/' }];
  app.chrome.tabs.onActivated.fire({ tabId: 8, windowId: 42 });
  assert.deepEqual(app.messages, [
    { version: 2, active: false, browserWindowId: 0 }
  ]);

  await new Promise(resolve => setImmediate(resolve));
  resolveOldTab([{ url: documentUrl }]);
  await staleLookup;
  assert.deepEqual(app.messages, [
    { version: 2, active: false, browserWindowId: 0 },
    { version: 2, active: false, browserWindowId: 42 }
  ]);
});

test('active report contains only origin and browser window ID', async () => {
  const app = await harness();
  await app.report();
  assert.deepEqual(app.messages, [{
    version: 2,
    active: true,
    origin: 'https://cad.onshape.com',
    browserWindowId: 42
  }]);
  const payload = JSON.stringify(app.messages[0]);
  assert.equal(payload.includes(documentId), false);
  assert.equal(payload.includes('private=1'), false);
});

test('saved page follows an element across document versions without leaking IDs', async () => {
  const app = await harness();
  app.setSavedPage(documentUrl, 'assembly');
  await app.report();
  assert.deepEqual(app.messages, [{
    version: 2,
    active: true,
    origin: 'https://cad.onshape.com',
    browserWindowId: 42,
    page: 'assembly'
  }]);
  assert.equal(JSON.stringify(app.messages).includes(documentId), false);
  assert.equal(JSON.stringify(app.messages).includes(elementId), false);

  app.messages.length = 0;
  app.setTabUrl(documentUrl.replace('/w/', '/v/'));
  await app.report();
  assert.equal(app.messages[0].page, 'assembly');

  app.messages.length = 0;
  app.setTabUrl(documentUrl.replace(elementId, 'f'.repeat(24)));
  await app.report();
  assert.equal('page' in app.messages[0], false);
});

test('focus change revokes keyboard permission before its asynchronous probe', async () => {
  const app = await harness();
  app.setSavedPage(documentUrl, 'part-studio');
  app.setKeyboardReady(true);
  app.chrome.runtime.onMessage.fire({ type: 'keyboardMotionChanged', enabled: true });
  await new Promise(resolve => setImmediate(resolve));
  app.messages.length = 0;
  await app.report();
  assert.equal(app.messages[0].keyboardReady, true);
  app.messages.length = 0;

  let resolveFocus;
  app.chrome.tabs.sendMessage = () => new Promise(resolve => { resolveFocus = resolve; });
  app.chrome.runtime.onMessage.fire({ type: 'keyboardFocusChanged' });
  assert.deepEqual(app.messages, [
    { version: 2, active: false, browserWindowId: 0 }
  ], 'old keyboard permission is revoked synchronously');
  await new Promise(resolve => setImmediate(resolve));
  resolveFocus({ keyboardReady: false });
  await new Promise(resolve => setImmediate(resolve));
  assert.equal(app.messages[1].active, true);
  assert.equal('keyboardReady' in app.messages[1], false);
});

test('default-off keyboard experiment preserves old host reports and ignores focus events', async () => {
  const app = await harness();
  app.setSavedPage(documentUrl, 'part-studio');
  app.setKeyboardReady(true);
  await app.report();
  assert.equal('keyboardReady' in app.messages[0], false);
  app.messages.length = 0;
  app.chrome.runtime.onMessage.fire({ type: 'keyboardFocusChanged' });
  assert.deepEqual(app.messages, [], 'no LCD/profile flash with experiment off');
});

test('stale startup preference cannot re-enable motion after popup disables it', async () => {
  const app = await harness({ deferPreference: true });
  app.chrome.runtime.onMessage.fire({ type: 'keyboardMotionChanged', enabled: false });
  app.resolveInitialPreference(true);
  await new Promise(resolve => setImmediate(resolve));
  app.messages.length = 0;
  app.setSavedPage(documentUrl, 'assembly');
  app.setKeyboardReady(true);
  await app.report();
  assert.equal('keyboardReady' in app.messages[0], false);
});

test('storage disable revokes motion even when popup cannot message background', async () => {
  const app = await harness();
  app.chrome.runtime.onMessage.fire({ type: 'keyboardMotionChanged', enabled: true });
  await new Promise(resolve => setImmediate(resolve));
  app.messages.length = 0;
  app.setSavedPage(documentUrl, 'assembly');
  app.setKeyboardReady(true);
  await app.report();
  assert.equal(app.messages[0].keyboardReady, true);
  app.messages.length = 0;
  await app.chrome.storage.local.set({ onshapeKeyboardMotionEnabled: false });
  assert.deepEqual(app.messages[0],
    { version: 2, active: false, browserWindowId: 0 });
  await new Promise(resolve => setImmediate(resolve));
  app.messages.length = 0;
  await app.report();
  assert.equal('keyboardReady' in app.messages[0], false);
});

test('focus script arms only after a graphics click and disarms for text or browser focus', async () => {
  const focusSource = fs.readFileSync(path.join(__dirname, '..', 'extension',
    'focus.js'), 'utf8');
  const documentEvents = new Map();
  const windowEvents = new Map();
  const runtimeMessages = [];
  let focused = true;
  const canvas = { tagName: 'CANVAS', isContentEditable: false,
    closest: () => null,
    getBoundingClientRect: () => ({ left: 10, right: 610, top: 20,
      bottom: 420, width: 600, height: 400 }) };
  const document = {
    activeElement: canvas,
    visibilityState: 'visible',
    hasFocus: () => focused,
    querySelectorAll: selector => {
      assert.equal(selector, 'canvas');
      return [canvas];
    },
    addEventListener: (name, callback) => { documentEvents.set(name, callback); }
  };
  const window = { addEventListener: (name, callback) => {
    windowEvents.set(name, callback);
  } };
  let probe;
  const chrome = { runtime: {
    onMessage: { addListener: callback => { probe = callback; } },
    sendMessage: async message => { runtimeMessages.push(message); }
  } };
  vm.runInNewContext(focusSource, { chrome, document, window });
  function ready() {
    let response;
    probe({ type: 'keyboardFocusProbe' }, null, value => { response = value; });
    return response.keyboardReady;
  }

  assert.equal(ready(), false);
  documentEvents.get('pointerdown')({ clientX: 100, clientY: 100,
    target: canvas, composedPath: () => [canvas, document] });
  assert.equal(ready(), true);
  assert.equal(JSON.stringify(runtimeMessages),
    '[{"type":"keyboardFocusChanged"}]');

  document.activeElement = { tagName: 'INPUT', isContentEditable: false,
    closest: () => null };
  documentEvents.get('focusin')();
  assert.equal(ready(), false);
  document.activeElement = canvas;
  documentEvents.get('pointerdown')({ clientX: 100, clientY: 100,
    target: canvas, composedPath: () => [canvas, document] });
  assert.equal(ready(), true);
  document.activeElement = { tagName: 'DIV', isContentEditable: false,
    closest: () => null,
    shadowRoot: { activeElement: { tagName: 'TEXTAREA', isContentEditable: false,
      closest: () => null } } };
  documentEvents.get('focusin')();
  assert.equal(ready(), false, 'shadow DOM editing field suspends motion');
  document.activeElement = canvas;
  documentEvents.get('pointerdown')({ clientX: 100, clientY: 100,
    target: canvas, composedPath: () => [canvas, document] });
  assert.equal(ready(), true);
  document.visibilityState = 'hidden';
  documentEvents.get('visibilitychange')();
  assert.equal(ready(), false, 'switching tabs disarms the prior viewport');
  document.visibilityState = 'visible';
  documentEvents.get('pointerdown')({ clientX: 100, clientY: 100,
    target: canvas, composedPath: () => [canvas, document] });
  assert.equal(ready(), true);
  documentEvents.get('contextmenu')();
  assert.equal(ready(), false, 'a context menu disarms navigation');
  const overlay = { tagName: 'DIV' };
  documentEvents.get('pointerdown')({ clientX: 100, clientY: 100,
    target: overlay, composedPath: () => [overlay, document] });
  assert.equal(ready(), false, 'an overlay inside canvas bounds cannot arm');
  documentEvents.get('pointerdown')({ clientX: 100, clientY: 100,
    target: canvas, composedPath: () => [canvas, document] });
  assert.equal(ready(), true);
  focused = false;
  windowEvents.get('blur')();
  assert.equal(ready(), false);
  focused = true;
  windowEvents.get('focus')();
  assert.equal(ready(), false, 'returning from the address bar needs a new graphics click');
  documentEvents.get('pointerdown')({ clientX: 700, clientY: 100,
    target: canvas, composedPath: () => [canvas, document] });
  assert.equal(ready(), false);
  assert.equal(JSON.stringify(runtimeMessages).includes(documentId), false);
});

test('unknown stored page is not forwarded and a page change revokes the old target', async () => {
  const app = await harness();
  app.setSavedPage(documentUrl, 'injected-command');
  await app.report();
  assert.equal('page' in app.messages[0], false);
  app.messages.length = 0;

  app.setSavedPage(documentUrl, 'drawing');
  app.chrome.runtime.onMessage.fire({ type: 'savedPageChanged' });
  assert.deepEqual(app.messages, [{ version: 2, active: false, browserWindowId: 0 }]);
  await new Promise(resolve => setImmediate(resolve));
  assert.equal(app.messages[1].page, 'drawing');
});

test('dashboard, another site, and unfocused window report inactive', async () => {
  const app = await harness();
  app.setTabUrl('https://cad.onshape.com/documents');
  await app.report();
  app.setTabUrl('https://example.com/');
  await app.report();
  app.setTabUrl(documentUrl);
  app.setWindow({ id: 42, focused: false });
  await app.report();
  assert.deepEqual(app.messages, [
    { version: 2, active: false, browserWindowId: 42 },
    { version: 2, active: false, browserWindowId: 42 },
    { version: 2, active: false, browserWindowId: 42 }
  ]);
});

test('reports the focused browser window ID and ignores a stale async lookup', async () => {
  const app = await harness();
  let resolveOld;
  app.chrome.windows.getLastFocused = () => new Promise(resolve => {
    resolveOld = resolve;
  });
  const oldLookup = app.report();

  app.setWindow({ id: 91, focused: true });
  app.chrome.windows.getLastFocused = async () => ({ id: 91, focused: true });
  app.chrome.windows.onFocusChanged.fire(91);
  assert.deepEqual(app.messages, [{
    version: 2,
    active: false,
    browserWindowId: 0
  }]);
  await new Promise(resolve => setImmediate(resolve));
  resolveOld({ id: 42, focused: true });
  // The older lookup may fail its tab query in this fake browser, but it must
  // never supersede the newer report.
  await oldLookup;

  assert.deepEqual(app.messages, [
    { version: 2, active: false, browserWindowId: 0 },
    {
      version: 2,
      active: true,
      origin: 'https://cad.onshape.com',
      browserWindowId: 91
    }
  ]);
});

test('popup saves and clears one element page without sending its URL', async () => {
  const popupSource = fs.readFileSync(path.join(__dirname, '..', 'extension',
    'popup.js'), 'utf8');
  const stored = new Map();
  const messages = [];
  let failEnableMessage = false;
  let failDisableMessage = false;
  let failDisableStore = false;
  const elements = new Map();
  for (const id of ['page', 'save', 'status', 'keyboardMotion']) {
    const listeners = new Map();
    elements.set(id, {
      value: '', disabled: true, checked: false, textContent: '',
      addEventListener(type, listener) { listeners.set(type, listener); },
      fire(type) { return listeners.get(type)(); }
    });
  }
  const chrome = {
    tabs: { query: async () => [{ url: documentUrl }] },
    storage: { local: {
      get: async key => ({ [key]: stored.get(key) }),
      set: async values => {
        for (const [key, value] of Object.entries(values)) {
          if (key === 'onshapeKeyboardMotionEnabled' && value === false &&
              failDisableStore) throw new Error('storage write failed');
          stored.set(key, value);
        }
      },
      remove: async key => { stored.delete(key); }
    } },
    runtime: { sendMessage: async message => {
      messages.push(message);
      if (message.type === 'keyboardMotionChanged' &&
          (message.enabled ? failEnableMessage : failDisableMessage))
        throw new Error('background unavailable');
    } }
  };
  const context = vm.createContext({
    chrome, URL,
    document: { getElementById: id => elements.get(id) }
  });
  vm.runInContext(identitySource, context);
  vm.runInContext(popupSource, context);
  await new Promise(resolve => setImmediate(resolve));
  const select = elements.get('page');
  const save = elements.get('save');
  const keyboardMotion = elements.get('keyboardMotion');
  assert.equal(save.disabled, false);
  assert.equal(keyboardMotion.disabled, false);
  assert.equal(keyboardMotion.checked, false);
  select.value = 'drawing';
  await save.fire('click');
  assert.equal(stored.size, 1);
  assert.equal([...stored.values()][0], 'drawing');
  assert.equal(JSON.stringify(messages), '[{"type":"savedPageChanged"}]');
  assert.equal(JSON.stringify(messages).includes(documentId), false);

  select.value = '';
  await save.fire('click');
  assert.equal(stored.size, 0);
  assert.equal(messages.length, 2);
  keyboardMotion.checked = true;
  await keyboardMotion.fire('change');
  assert.equal(stored.get('onshapeKeyboardMotionEnabled'), true);
  assert.equal(JSON.stringify(messages.at(-1)),
    '{"type":"keyboardMotionChanged","enabled":true}');
  keyboardMotion.checked = false;
  await keyboardMotion.fire('change');
  assert.equal(stored.get('onshapeKeyboardMotionEnabled'), false);
  assert.equal(stored.size, 1);
  assert.equal(messages.length, 4);

  failEnableMessage = true;
  keyboardMotion.checked = true;
  await keyboardMotion.fire('change');
  assert.equal(stored.get('onshapeKeyboardMotionEnabled'), false,
    'failed enable must roll back persisted permission');
  assert.equal(keyboardMotion.checked, false);
  failEnableMessage = false;
  keyboardMotion.checked = true;
  await keyboardMotion.fire('change');
  assert.equal(stored.get('onshapeKeyboardMotionEnabled'), true);

  failDisableMessage = true;
  keyboardMotion.checked = false;
  await keyboardMotion.fire('change');
  assert.equal(stored.get('onshapeKeyboardMotionEnabled'), false,
    'failed disable message must still clear persisted permission');
  assert.equal(keyboardMotion.checked, false);

  failDisableMessage = false;
  keyboardMotion.checked = true;
  await keyboardMotion.fire('change');
  failDisableStore = true;
  keyboardMotion.checked = false;
  await keyboardMotion.fire('change');
  assert.equal(stored.has('onshapeKeyboardMotionEnabled'), false,
    'failed false write falls back to removing persisted permission');
  assert.equal(keyboardMotion.checked, false);
});
