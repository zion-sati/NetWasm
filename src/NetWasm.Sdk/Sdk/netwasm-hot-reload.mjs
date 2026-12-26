// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// The build puts this module into a hot-reload build's site as netwasm.hot-reload.mjs, first in every HTML file and in each
// generated page and worker module. It knows the programs that run here, looks at the newest build whenever the server says
// there is one, and gives the programs what changed. What cannot take an edit has the page reload. A page tells its
// workers, and one page of the origin listens to the server for all of them, since a browser allows few connections.

// The digest of the site's other files as this module was built, which the build fills in.
const loadedSite = "NETWASM_SITE_DIGEST";
const patchImports = "netwasm.hotreload";
const buildSection = "netwasm.hotreload.build";
// Has the program's update handlers run, if it has any.
const updatedExport = "netwasm.hotreload.updated";
const missingWait = 30_000;
const missingInterval = 250;
const retryInterval = 1000;

const inPage = typeof document !== "undefined";
const address = name => new URL(name, import.meta.url).href;
// An origin can hold several sites, each in a folder of its own.
const stream = address("netwasm.hot-reload.events");
const channel = new BroadcastChannel(stream);
const { instantiate, instantiateStreaming } = WebAssembly;
const say = line => console.info(`NetWasm: ${line}`);
const sleep = time => new Promise(done => setTimeout(done, time));

// The programs that run here, each with its build and its instance, which its owner may drop.
let programs = [];
// The newest build of each program, by name, and why a program at another build starts again.
let newest = new Map();
// Whether a program has started in the page or in a worker.
let anyStarted = false;

const isNewest = (name, build) => (newest.get(name)?.build ?? build) === build;

const readBuild = module => {
  const [content] = WebAssembly.Module.customSections(module, buildSection);
  return content === undefined ? null : JSON.parse(new TextDecoder().decode(content));
};

// A hot-reload build can import more than an ordinary one, and an app's own host may lack it: the browser's error would name
// one import and no cause.
const nameMissing = (module, imports) => {
  if (!(module instanceof WebAssembly.Module)) return;
  const build = readBuild(module);
  if (build === null) return;
  const missing = WebAssembly.Module.imports(module).filter(needed => imports?.[needed.module]?.[needed.name] === undefined);
  if (missing.length === 0) return;
  console.error(`NetWasm: the app's host does not supply what the hot-reload build of ${build.program} imports: ` +
    `${missing.map(needed => `${needed.module} ${needed.name}`).join(", ")}. ` +
    "Supply it, or set the NetWasmHotReload property to false.");
};

const observe = (module, instance) => {
  const build = readBuild(module);
  if (build === null) return;
  programs.push({ name: build.program, build: build.build, instance: new WeakRef(instance) });
  if (inPage) started(build);
  else channel.postMessage({ started: build });
};

const observed = start => async (source, ...rest) => {
  nameMissing(source, rest[0]);
  const result = await start(source, ...rest);
  if (result.instance === undefined) observe(source, result);
  else observe(result.module, result.instance);
  return result;
};
WebAssembly.instantiate = observed(instantiate);
WebAssembly.instantiateStreaming = observed(instantiateStreaming);
WebAssembly.Instance = new Proxy(WebAssembly.Instance, {
  construct(target, values, constructor) {
    nameMissing(...values);
    const instance = Reflect.construct(target, values, constructor);
    observe(values[0], instance);
    return instance;
  },
});

// The programs that run here and are not at their newest build, each with its exports.
const behind = () => {
  programs = programs.filter(program => program.instance.deref() !== undefined);
  return programs.filter(({ name, build }) => !isNewest(name, build)).map(program => [program, program.instance.deref().exports]);
};

// A program's host prepares for the edit first: it reads the names of the types the edit adds.
const prepareHosts = async () => {
  const edit = Object.assign(new Event("netwasm-hot-reload-hosts"), { pending: [] });
  globalThis.dispatchEvent(edit);
  await Promise.all(edit.pending);
};

// Gives the programs here their patches, by name; gives back why the page has to reload, or null.
const settle = async patches => {
  const edited = behind();
  if (edited.length !== 0) await prepareHosts();
  for (const [program, exports] of edited) {
    const { build, from, reason } = newest.get(program.name);
    const patch = patches.get(program.name);
    if (patch === undefined || from !== program.build) return reason;
    try {
      await instantiate(await WebAssembly.compile(patch), { [patchImports]: exports });
      program.build = build;
      exports[updatedExport]?.();
    } catch (error) {
      return `the edit could not be applied to ${program.name}: ${error.message}`;
    }
  }
  return null;
};

// The page's own part.

let lastContent;
let shared;
let blocked = false;
let looking = Promise.resolve();
let raisedFor;
let saidFor;

const started = ({ program, build }) => {
  anyStarted = true;
  if (isNewest(program, build)) return;
  reloadFor(`${program} started from an older build`, lastContent);
};

const digest = async bytes => [...new Uint8Array(await crypto.subtle.digest("SHA-256", bytes))]
  .map(value => value.toString(16).padStart(2, "0")).join("");

// Every request has an address of its own, so that no cache answers it with an old file.
const read = async (name, version) => {
  try {
    const response = await fetch(`${address(name)}?${version}`, { cache: "no-store" });
    return response.ok ? response : null;
  } catch {
    return null;
  }
};

// A server that sends its start page for what it does not find sends no JSON.
const parse = content => {
  try {
    return JSON.parse(content ?? null);
  } catch {
    return null;
  }
};

// The patches from the builds seen last to these, or null if one is not the one the site names.
const readPatches = async named => {
  const patches = new Map();
  for (const [name, { build, patch }] of Object.entries(named)) {
    if (patch === null || isNewest(name, build)) continue;
    const bytes = await (await read(patch.path, patch.sha256))?.arrayBuffer();
    // Only a secure context can check a digest. The patch names its builds, and one cut short does not compile.
    if (bytes === undefined || (crypto.subtle !== undefined && await digest(bytes) !== patch.sha256)) return null;
    patches.set(name, bytes);
  }
  return patches;
};

// Reads the newest build with its patches. The JSON file is replaced last, so a patch that is not the one it names belongs
// to a build still being written.
const readNewest = async () => {
  for (const end = Date.now() + missingWait; !blocked && Date.now() < end; await sleep(missingInterval)) {
    const time = Date.now();
    const content = await (await read("netwasm.hot-reload.json", crypto.randomUUID?.() ?? `${Date.now()}`))?.text();
    const site = parse(content);
    if (site === null) continue;
    const patches = await readPatches(site.programs);
    if (patches !== null) return { content, site, patches, time };
  }
  return null;
};

const reasonOf = ({ from, restart }) => restart ??
  (from === null ? "the build before this one is not known, as after a clean" : "the page missed a build");

// A cache that serves an old file would have the page reload again and again, so it reloads once for each build.
const reloadFor = (reason, content) => {
  if (raisedFor === content) return { outcome: "reload", reason };
  if (sessionStorage.getItem(stream) === content) {
    const cached = "the page reloaded for this build already, and a cache or a service worker may still serve an old file";
    if (saidFor !== content) say(`${cached}.`);
    saidFor = content;
    return { outcome: "current", reason: cached };
  }
  raisedFor = content;
  sessionStorage.setItem(stream, content);
  say(`the page reloads: ${reason}.`);
  if (dispatchEvent(new CustomEvent("netwasm-reload", { cancelable: true, detail: { reason } }))) location.reload();
  return { outcome: "reload", reason };
};

const look = async () => {
  const start = performance.now();
  const found = await readNewest();
  if (found === null) {
    if (lastContent !== undefined && !blocked) return reloadFor("the site has had no whole build for 30 seconds", "none");
    const unread = `the page cannot read ${address("netwasm.hot-reload.json")}, so no edit reaches it`;
    if (!blocked) say(`${unread}.`);
    return { outcome: "current", reason: unread };
  }
  const { content, site, patches, time } = found;
  if (site.site !== loadedSite) return reloadFor("another file of the site changed", content);
  const first = lastContent === undefined;
  const changed = Object.entries(site.programs).filter(([name, { build }]) => newest.get(name)?.build !== build);
  lastContent = content;
  newest = new Map(Object.entries(site.programs)
    .map(([name, { build, from, restart }]) => [name, { build, from, reason: reasonOf({ from, restart }) }]));
  // A page still starting may hold files of both builds.
  if (!first && changed.length !== 0 && !anyStarted) return reloadFor("the program had not started before the edit", content);
  const moved = !first && changed.length !== 0 || behind().length !== 0;
  channel.postMessage({ newest, patches, time, content });
  const reason = await settle(patches);
  if (reason !== null) return reloadFor(reason, content);
  if (!moved) return { outcome: "current" };
  say(`the edit was applied in ${Math.round(performance.now() - start)} ms.`);
  return { outcome: "applied" };
};

/**
 * Looks at the newest build and gives it to the page. Calls run one after another, and those that come while one waits
 * share it.
 */
export function update() {
  const next = () => {
    shared = undefined;
    return look();
  };
  shared ??= looking = looking.then(next, next);
  return shared;
}

// Whether the server has the stream. One that calls update() in the page itself need not.
let announces = false;

// Listens to the server until the signal says to stop.
const listen = signal => {
  let events;
  const tell = () => {
    announces = true;
    channel.postMessage({ look: true });
    update();
  };
  // A browser connects again by itself after a lost connection, but not after an answer that is no stream, such as a
  // proxy's while the server starts again.
  const retry = async () => {
    if (!announces || events.readyState !== EventSource.CLOSED) return;
    await sleep(retryInterval);
    if (!signal?.aborted) open();
  };
  const open = () => {
    try {
      events = new EventSource(stream);
    } catch {
      return; // WebKit throws where a Content-Security-Policy blocks the stream; others only report it.
    }
    events.onopen = tell;
    events.onmessage = tell;
    events.onerror = retry;
  };
  open();
  signal?.addEventListener("abort", () => events?.close());
};

// Whether the window this page is a frame of listens; one of another origin does not say.
const topListens = () => {
  try {
    return top !== self && top.netwasmHotReload !== undefined;
  } catch {
    return false;
  }
};

// One page of the origin holds the lock and the stream; the next takes both when it closes. Without locks, which need a
// secure context, each page has a stream of its own while it is shown.
const connect = () => {
  if (topListens()) return;
  if (navigator.locks !== undefined) {
    navigator.locks.request(stream, () => new Promise(() => listen()));
    return;
  }
  let shown;
  const follow = () => {
    shown?.abort();
    shown = undefined;
    if (document.visibilityState !== "visible") return;
    shown = new AbortController();
    listen(shown.signal);
  };
  document.addEventListener("visibilitychange", follow);
  follow();
};

if (inPage) {
  globalThis.netwasmHotReload = Object.freeze({ update });
  document.addEventListener("securitypolicyviolation", ({ effectiveDirective, blockedURI }) => {
    if (blocked || effectiveDirective !== "connect-src" || !blockedURI.startsWith(address("netwasm.hot-reload."))) return;
    blocked = true;
    say("hot reload needs connect-src 'self' in the page's Content-Security-Policy.");
  });
  channel.onmessage = ({ data }) => {
    if (data.started !== undefined) started(data.started);
    if (data.look) {
      announces = true;
      update();
    }
    // Every worker tells every page. This page's own had their say before it reloaded, for that build and earlier ones.
    if (data.reload !== undefined && data.time > performance.timeOrigin && sessionStorage.getItem(stream) !== data.content) {
      reloadFor(data.reload, data.content);
    }
  };
  update();
  connect();
} else {
  // Every page tells every worker, and one that read the site earlier can be heard later.
  let newestTime = 0;
  channel.onmessage = ({ data }) => {
    if (data.newest === undefined || data.time < newestTime) return;
    newestTime = data.time;
    looking = looking.then(async () => {
      newest = data.newest;
      const reason = await settle(data.patches);
      if (reason !== null) channel.postMessage({ reload: reason, content: data.content, time: data.time });
    });
  };
}
