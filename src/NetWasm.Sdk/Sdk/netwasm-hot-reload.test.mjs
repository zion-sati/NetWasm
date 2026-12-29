// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import assert from "node:assert/strict";
import { createHash, webcrypto } from "node:crypto";
import { readFileSync } from "node:fs";
import test from "node:test";
import { fileURLToPath } from "node:url";
import { runInNewContext } from "node:vm";

const file = fileURLToPath(new URL("./netwasm-hot-reload.mjs", import.meta.url));
// A page or worker of the tests is a context of its own, which runs scripts only. The replacements keep every length, so
// that coverage finds its lines.
const script = readFileSync(file, "utf8")
  .replace("export function", "       function").replace("import.meta.url", "moduleAddress__");
const folder = "http://localhost:5080/browser/";

const encoder = new TextEncoder();
const section = (id, ...content) => [id, content.length, ...content];
const text = value => { const bytes = encoder.encode(value); return [bytes.length, ...bytes]; };
const custom = (name, content) => section(0, ...text(name), ...encoder.encode(content));
const module = (...sections) => Uint8Array.from([0, 0x61, 0x73, 0x6d, 1, 0, 0, 0, ...sections.flat()]);

// A program of a hot-reload build: a mutable global that holds the number of its last patch.
const program = (build, name = "App") => module(
  section(6, 1, 0x7f, 1, 0x41, 0, 0x0b),
  section(7, 1, ...text("last"), 3, 0),
  custom("netwasm.hotreload.build", JSON.stringify({ program: name, build })));

// The same with update handlers, which add 100 to the number.
const programWithHandlers = build => module(
  section(1, 1, 0x60, 0, 0),
  section(3, 1, 0),
  section(6, 1, 0x7f, 1, 0x41, 0, 0x0b),
  section(7, 2, ...text("last"), 3, 0, ...text("netwasm.hotreload.updated"), 0, 0),
  section(10, 1, 10, 0, 0x23, 0, 0x41, 0xe4, 0, 0x6a, 0x24, 0, 0x0b),
  custom("netwasm.hotreload.build", JSON.stringify({ program: "App", build })));

// A patch that writes its number into the program's global as it starts.
const patch = number => module(
  section(1, 1, 0x60, 0, 0),
  section(2, 1, ...text("netwasm.hotreload"), ...text("last"), 3, 0x7f, 1),
  section(3, 1, 0),
  section(8, 0),
  section(10, 1, 6, 0, 0x41, number, 0x24, 0, 0x0b));

const last = instance => instance.exports.last.value;
// What a page has other threads do. Everything else it does is done within a few turns of the event loop.
let atWork = 0;
const counted = work => async (...parameters) => {
  atWork++;
  try { return await work(...parameters); } finally { atWork--; }
};
// Waits until the pages have nothing left to do, however slow the machine is.
const quiet = async () => {
  for (let turns = 0; turns < 50; turns++) {
    await new Promise(resolve => setImmediate(resolve));
    if (atWork > 0) turns = 0;
  }
};

// A development server's site and the pages and workers that show it, joined as those of one origin are.
class Site {
  files = new Map();
  requests = [];
  channels = [];
  streams = [];
  waiting = [];
  time = 0;

  // The files of a build: its programs, each with its build and what else the test says of it.
  build(programs, site = "NETWASM_SITE_DIGEST") {
    const place = (path, bytes) => {
      if (bytes === undefined) return null;
      this.files.set(path, bytes);
      return { path, sha256: createHash("sha256").update(bytes).digest("hex") };
    };
    const entries = Object.entries(programs).map(([name, { patch: edit, load, ...build }]) => [name, {
      module: build.build, from: null, restart: null, ...build,
      patch: place(`${name}.wasm.patch.wasm`, edit), load: place(`${name}.wasm.load.wasm`, load),
    }]);
    this.files.set("netwasm.hot-reload.json", JSON.stringify({ site, programs: Object.fromEntries(entries) }));
  }

  // The server's message that a build is ready.
  async tell() {
    for (const stream of this.streams) stream.onmessage();
    await quiet();
  }

  run(globals) {
    const site = this;
    const page = { lines: [], errors: [], reloads: 0, reasons: [], hears: {}, held: [] };
    // The module replaces functions of its own WebAssembly object.
    page.wasm = Object.create(WebAssembly, {
      Instance: { value: WebAssembly.Instance, writable: true },
      compile: { value: counted(WebAssembly.compile), writable: true },
      // A page's program runs as long as the page: the module holds it weakly, and most tests drop it.
      instantiate: { value: counted(async (...parameters) => {
        const started = await WebAssembly.instantiate(...parameters);
        page.held.push(started);
        return started;
      }), writable: true },
      instantiateStreaming: { value: async (source, imports) => WebAssembly.instantiate(await (await source).arrayBuffer(), imports), writable: true },
    });
    page.context = {
      moduleAddress__: `${folder}netwasm.hot-reload.mjs`, WebAssembly: page.wasm, TextDecoder, URL, AbortController,
      performance: { now: () => 0, timeOrigin: site.time - 1 },
      crypto: {
        randomUUID: () => webcrypto.randomUUID(),
        subtle: { digest: counted((...parameters) => webcrypto.subtle.digest(...parameters)) },
      },
      console: { info: line => page.lines.push(line), error: line => page.errors.push(line) },
      Date: { now: () => site.time },
      setTimeout: (done, time) => { site.time += time; site.onWait?.(); setImmediate(done); },
      BroadcastChannel: class {
        constructor(name) { assert.equal(name, `${folder}netwasm.hot-reload.events`); site.channels.push(this); }
        postMessage(data) {
          for (const channel of site.channels) if (channel !== this) channel.onmessage({ data: structuredClone(data) });
        }
      },
      Event, dispatchEvent: event => page.prepare?.(event),
      addEventListener: (name, listener) => { page.hears[name] = listener; },
      fetch: async (url, options) => {
        assert.deepEqual({ ...options }, { cache: "no-store" });
        const { pathname, search } = new URL(url);
        site.requests.push(pathname + search);
        if (site.down) throw new TypeError("Failed to fetch");
        const content = site.files.get(pathname.slice("/browser/".length));
        return content === undefined ? new Response(site.fallback ?? "Not found", { status: site.fallback ? 200 : 404 }) : new Response(content);
      },
      ...globals,
    };
    runInNewContext(script, page.context, { filename: file });
    return page;
  }

  // The stream of the page that listens ends, for good or until the browser connects again.
  async lose(readyState) {
    const [stream] = this.streams.splice(0, 1);
    stream.readyState = readyState;
    await stream.onerror();
    await quiet();
  }

  async openPage(globals = {}) {
    const site = this;
    const listeners = {};
    const stored = new Map();
    const page = this.run({
      document: {
        visibilityState: "visible",
        addEventListener: (name, listener) => { listeners[name] = listener; },
      },
      location: { reload: () => { page.reloads++; } },
      sessionStorage: { getItem: name => stored.get(name) ?? null, setItem: (name, value) => stored.set(name, value), removeItem: name => stored.delete(name) },
      CustomEvent: class { constructor(type, options) { Object.assign(this, options, { type }); } },
      dispatchEvent: event => {
        if (event.type === "netwasm-hot-reload-hosts") return page.prepare?.(event);
        assert.equal(event.type, "netwasm-reload");
        assert.ok(event.cancelable);
        page.reasons.push(event.detail.reason);
        return !page.keeps;
      },
      navigator: { locks: { request: (name, held) => {
        assert.equal(name, `${folder}netwasm.hot-reload.events`);
        site.waiting.push(held);
        if (site.waiting.length === 1) held();
      } } },
      EventSource: class {
        static CLOSED = 2;
        readyState = 1;
        constructor(url) { assert.equal(url, `${folder}netwasm.hot-reload.events`); site.streams.push(this); }
        close() { site.streams.splice(site.streams.indexOf(this), 1); }
      },
      self: this,
      top: this,
      ...globals,
    });
    page.listeners = listeners;
    page.stored = stored;
    page.update = async () => ({ ...await page.context.netwasmHotReload.update() });
    await quiet();
    return page;
  }

  openWorker() {
    return this.run({});
  }
}

const applied = /^NetWasm: the edit was applied in \d+ ms\.$/u;
const open = async (site, build = "a") => {
  site.build({ App: { build } });
  return site.openPage();
};

test("a page's program takes each edit in order", async () => {
  const site = new Site();
  const page = await open(site);
  const { wasm } = page;
  const started = [
    (await wasm.instantiate(program("a"))).instance,
    await wasm.instantiate(await WebAssembly.compile(program("a")), {}),
    (await wasm.instantiateStreaming(Promise.resolve(new Response(program("a"))))).instance,
    new wasm.Instance(new WebAssembly.Module(program("a"))),
  ];
  assert.ok(started[3] instanceof wasm.Instance);
  site.build({ App: { build: "b", from: "a", patch: patch(1) } });
  await site.tell();
  assert.deepEqual(started.map(last), [1, 1, 1, 1]);
  site.build({ App: { build: "c", from: "b", patch: patch(2) } });
  assert.deepEqual(await page.update(), { outcome: "applied" });
  assert.deepEqual(started.map(last), [2, 2, 2, 2]);
  // The same build again changes nothing.
  assert.deepEqual(await page.update(), { outcome: "current" });
  // One that started from the newest build already has the edits.
  const late = (await wasm.instantiate(program("c"))).instance;
  assert.deepEqual(await page.update(), { outcome: "current" });
  assert.equal(last(late), 0);
  assert.equal(page.reloads, 0);
  assert.equal(page.lines.length, 2);
  for (const line of page.lines) assert.match(line, applied);
});

test("a program's update handlers run once it has the edit", async () => {
  const site = new Site();
  const page = await open(site);
  const started = (await page.wasm.instantiate(programWithHandlers("a"))).instance;
  site.build({ App: { build: "b", from: "a", patch: patch(1) } });

test("a program's host is ready for an edit before the program has it", async () => {
  const site = new Site();
  const places = await Promise.all([await open(site), site.openWorker()].map(async place => {
    const seen = [];
    // Nothing takes an edit of a program that does not run.
    await place.wasm.instantiate(program("z", "Other"));
    const { instance } = await place.wasm.instantiate(program("a"));
    place.prepare = event => event.pending.push(Promise.resolve().then(() => seen.push(last(instance))));
    return { seen, instance };
  }));
  site.build({ App: { build: "b", from: "a", patch: patch(1) } });
  await site.tell();
  site.build({ App: { build: "c", from: "b", patch: patch(2) } });
  await site.tell();
  for (const { seen, instance } of places) {
    assert.deepEqual(seen, [0, 1]);
    assert.equal(last(instance), 2);
  }
});
  await site.tell();
  assert.equal(last(started), 101);
});

test("no request has the address of an earlier one", async () => {
  const site = new Site();
  // The page has this build already, so it reads no patch.
  site.build({ App: { build: "a", from: "z", patch: patch(7) } });
  const page = await site.openPage();
  assert.ok(site.requests.every(request => request.startsWith("/browser/netwasm.hot-reload.json?")));
  await page.wasm.instantiate(program("a"));
  const bytes = patch(1);
  site.build({ App: { build: "b", from: "a", patch: bytes } });
  await site.tell();
  assert.equal(new Set(site.requests).size, site.requests.length);
  assert.ok(site.requests.includes(`/browser/App.wasm.patch.wasm?${createHash("sha256").update(bytes).digest("hex")}`));
});

test("an edit reaches the programs of its own project", async () => {
  const site = new Site();
  site.build({ App: { build: "a" }, Sum: { build: "x" } });
  const page = await site.openPage();
  const app = (await page.wasm.instantiate(program("a"))).instance;
  const sum = (await page.wasm.instantiate(program("x", "Sum"))).instance;
  const other = (await page.wasm.instantiate(program("q", "Other"))).instance;
  const library = await page.wasm.instantiate(module());
  assert.ok(library.instance);
  site.build({ App: { build: "a" }, Sum: { build: "y", from: "x", patch: patch(3) } });
  await site.tell();
  assert.deepEqual([last(app), last(sum), last(other)], [0, 3, 0]);
  assert.equal(page.reloads, 0);
});

test("a page passes each edit to its workers", async () => {
  const site = new Site();
  const page = await open(site);
  const worker = site.openWorker();
  const started = (await worker.wasm.instantiate(program("a"))).instance;
  site.build({ App: { build: "b", from: "a", patch: patch(1) } });
  await site.tell();
  assert.equal(last(started), 1);
  assert.equal(page.reloads, 0);
  site.build({ App: { build: "d", from: "c", patch: patch(2) } });
  await site.tell();
  assert.deepEqual(page.reasons, ["the page missed a build"]);
});

test("a worker takes no older news after newer", async () => {
  const site = new Site();
  const page = await open(site);
  const worker = site.openWorker();
  const started = (await worker.wasm.instantiate(program("a"))).instance;
  const older = { newest: new Map([["App", { build: "a", from: null, reason: "older" }]]), patches: new Map(), time: site.time };
  site.time += 10;
  site.build({ App: { build: "b", from: "a", patch: patch(1) } });
  await site.tell();
  assert.equal(last(started), 1);
  // Another page read the site before that edit and is heard now.
  for (const channel of [...site.channels]) channel.onmessage({ data: older });
  await quiet();
  assert.equal(page.reloads, 0);
  site.build({ App: { build: "c", from: "b", patch: patch(2) } });
  await site.tell();
  assert.equal(last(started), 2);
});

test("another page's worker names the build it is behind", async () => {
  const site = new Site();
  const page = await open(site);
  const { sessionStorage } = page.context;
  site.build({ App: { build: "a" }, Other: { build: "b", from: "a", restart: "the page missed a build" } });
  const seen = site.files.get("netwasm.hot-reload.json");
  const answer = { reload: "the page missed a build", content: seen, time: site.time };
  const hear = async data => {
    for (const channel of [...site.channels]) channel.onmessage({ data });
    await quiet();
  };
  // This page has not looked at that build yet. It reloads for it, not for the one it has.
  await hear(answer);
  assert.deepEqual(page.reasons, ["the page missed a build"]);
  assert.equal(page.stored.get(`${folder}netwasm.hot-reload.events`), answer.content);
  // After the reload, other pages' workers can still speak of that build, and of one before it.
  site.time += 10;
  const again = await site.openPage({ sessionStorage });
  await hear({ ...answer, time: site.time });
  await hear({ ...answer, content: "the build before it" });
  assert.deepEqual([again.reloads, again.lines], [0, []]);
});

test("a page reloads with the reason of what it found", async () => {
  const cases = [
    [{ build: "b", from: "a", restart: "the type App.Gone was removed" }, "the type App.Gone was removed"],
    [{ build: "b" }, "the build before this one is not known, as after a clean"],
    [{ build: "c", from: "b", patch: patch(1) }, "the page missed a build"],
    [{ build: "b", from: "a", patch: Uint8Array.of(1) }, /^the edit could not be applied to App: .*WebAssembly/u],
  ];
  for (const [build, reason] of cases) {
    const site = new Site();
    const page = await open(site);
    await page.wasm.instantiate(program("a"));
    site.build({ App: build });
    const result = await page.update();
    assert.equal(result.outcome, "reload");
    if (typeof reason === "string") assert.equal(result.reason, reason);
    else assert.match(result.reason, reason);
    assert.deepEqual(page.lines, [`NetWasm: the page reloads: ${result.reason}.`]);
    assert.deepEqual(page.reasons, [result.reason]);
    assert.equal(page.reloads, 1);
  }
});

// The compiler can end before it has kept an edit that the page already has.
test("an edit that starts from an older build than the page's is not applied on top", async () => {
  const site = new Site();
  const page = await open(site);
  const started = (await page.wasm.instantiate(program("a"))).instance;
  site.build({ App: { build: "b", from: "a", patch: patch(1) } });
  await site.tell();
  assert.equal(last(started), 1);
  site.build({ App: { build: "c", module: "a", from: "a", patch: patch(2), load: patch(3) } });
  await site.tell();
  assert.equal(last(started), 1);
  assert.deepEqual([page.reloads, page.reasons], [1, ["the page missed a build"]]);
  // The page that loads again has everything since its module was built.
  const again = await site.openPage({ sessionStorage: page.context.sessionStorage });
  assert.equal(last((await again.wasm.instantiate(program("a"))).instance), 3);
  assert.equal(again.reloads, 0);
});

test("another file of the site has the page reload", async () => {
  const site = new Site();
  const page = await open(site);
  await page.wasm.instantiate(program("a"));
  site.build({ App: { build: "a" } }, "another site");
  assert.deepEqual(await page.update(), { outcome: "reload", reason: "another file of the site changed" });
});

test("a program that had not started has the page reload", async () => {
  const site = new Site();
  const page = await open(site);
  site.build({ App: { build: "b", from: "a", patch: patch(1) } });
  await site.tell();
  assert.deepEqual(page.reasons, ["the program had not started before the edit"]);

  // Its files were read before the edit.
  const refused = /^Error: App does not start: App started from an older build\.$/u;
  const second = await open(site, "b");
  await assert.rejects(second.wasm.instantiate(program("a")), refused);
  assert.deepEqual(second.reasons, ["App started from an older build"]);
  const third = await open(site, "b");
  await assert.rejects(site.openWorker().wasm.instantiate(program("a")), refused);
  assert.deepEqual(third.reasons, ["App started from an older build"]);
});

// The build "c" of a site whose module is of the build "a": the load patch writes 30, and each edit its own number.
const edited = { build: "c", module: "a", from: "b", patch: patch(3), load: patch(30) };

test("a program starts with the edits its module lacks", async () => {
  const site = new Site();
  site.build({ App: edited });
  const page = await site.openPage();
  const worker = site.openWorker();
  const started = [
    (await page.wasm.instantiate(program("a"))).instance,
    await page.wasm.instantiate(await WebAssembly.compile(program("a")), {}),
    (await page.wasm.instantiateStreaming(Promise.resolve(new Response(program("a"))))).instance,
    (await worker.wasm.instantiate(program("a"))).instance,
  ];
  assert.deepEqual(started.map(last), [30, 30, 30, 30]);
  // It is at the newest build, so the next edit reaches it as any other.
  site.build({ App: { build: "d", module: "a", from: "c", patch: patch(4), load: patch(40) } });
  await site.tell();
  assert.deepEqual(started.map(last), [4, 4, 4, 4]);
  assert.equal((await page.wasm.instantiate(program("a"))).instance.exports.last.value, 40);
  // The module is whole again.
  site.build({ App: { build: "e", from: "d", patch: patch(5) } });
  await site.tell();
  assert.deepEqual(started.map(last), [5, 5, 5, 5]);
  assert.equal(last((await page.wasm.instantiate(program("e"))).instance), 0);
  assert.deepEqual([page.reloads, page.errors], [0, []]);
});

test("a program that starts at once takes the edits after it", async () => {
  const site = new Site();
  site.build({ App: { ...edited, build: "b", from: "a", patch: patch(2) } });
  const page = await site.openPage();
  const instance = new page.wasm.Instance(new WebAssembly.Module(program("a")));
  await quiet();
  assert.equal(page.reloads, 1);
  assert.equal(last(instance), 0);
});

test("two edits while a page starts leave it at one build", async () => {
  const second = { build: "d", module: "a", from: "c", patch: patch(4), load: patch(40) };
  const third = { build: "e", module: "a", from: "d", patch: patch(5), load: patch(50) };
  for (const running of [false, true]) {
    const site = new Site();
    site.build({ App: edited });
    const page = await site.openPage();
    const first = running ? (await page.wasm.instantiate(program("a"))).instance : null;
    // The files of one build after the other come while the page waits for those of the build it knows.
    site.files.set("App.wasm.load.wasm", second.load);
    const steps = [() => site.build({ App: second }), () => site.build({ App: third })];
    const { fetch } = page.context;
    page.context.fetch = async (...request) => {
      const response = await fetch(...request);
      if (request[0].includes(".load.wasm")) steps.shift()?.();
      return response;
    };
    const starting = page.wasm.instantiate(program("a"));
    if (running) {
      const { instance } = await starting;
      assert.deepEqual([last(first), last(instance)], [4, 40]);
      await site.tell();
      assert.deepEqual([last(first), last(instance)], [5, 5]);
      assert.equal(page.reloads, 0);
    } else {
      await assert.rejects(starting, /^Error: App does not start: the program had not started before the edit\.$/u);
      assert.equal(page.reloads, 1);
    }
  }
});

test("a program does not start without the edits its module lacks", async () => {
  const start = async (build, change = () => {}) => {
    const site = new Site();
    site.build({ App: build });
    const page = await site.openPage();
    change(site);
    const error = await page.wasm.instantiate(program("a")).then(() => null, ({ message }) => message);
    return { site, page, error };
  };
  // One cut short that has the digest the record names, and one that does not have it.
  const broken = await start({ ...edited, load: patch(30).slice(0, 30) });
  assert.match(broken.error, /^App does not start: the edit could not be applied to App: .*WebAssembly/u);
  assert.equal(broken.page.reloads, 1);
  const missing = await start(edited, site => site.files.delete("App.wasm.load.wasm"));
  assert.equal(missing.error, "App does not start: the newest edits cannot be read.");
  assert.equal(missing.site.time, 30_000);
  assert.equal(missing.page.reloads, 1);
  // The whole module was made again, and the page has the one before it.
  const replaced = await start({ build: "d", from: "c", patch: patch(4) });
  assert.equal(replaced.error, "App does not start: App started from an older build.");
});

test("a program does not start where its newest build is not known", async () => {
  const reason = "App does not start: the site's newest build cannot be read.";
  for (const place of ["openPage", "openWorker"]) {
    const site = new Site();
    const page = await site[place]();
    await assert.rejects(page.wasm.instantiate(program("a")), { message: reason });
    assert.equal(page.reloads, 0);
    // Another module is none of its business.
    assert.ok((await page.wasm.instantiate(module())).instance);
  }
});

test("a worker that read a newer build than the page has the page look", async () => {
  const site = new Site();
  const page = await open(site);
  const first = (await page.wasm.instantiate(program("a"))).instance;
  site.build({ App: { build: "b", module: "a", from: "a", patch: patch(2), load: patch(20) } });
  const worker = site.openWorker();
  const second = (await worker.wasm.instantiate(program("a"))).instance;
  await quiet();
  assert.deepEqual([last(first), last(second), page.reloads], [2, 20, 0]);
});

test("a page can reload in its own way", async () => {
  const site = new Site();
  const page = await open(site);
  page.keeps = true;
  site.build({ App: { build: "a" } }, "another site");
  await page.update();
  // It hears of a build once.
  assert.equal((await page.update()).outcome, "reload");
  assert.equal(page.reasons.length, 1);
  assert.equal(page.reloads, 0);
});

// A class is added and taken back, twice: the record says the same after both, and the page has the class each time.
test("a page reloads again for the same build once it had another", async () => {
  const site = new Site();
  const gone = { App: { build: "a", from: "b", restart: "Added is gone" } };
  const added = { App: { build: "b", module: "a", from: "a", patch: patch(1), load: patch(1) } };
  const first = await open(site);
  await first.wasm.instantiate(program("a"));
  site.build(added);
  await site.tell();
  site.build(gone);
  await site.tell();
  assert.equal(first.reloads, 1);
  site.streams.length = site.waiting.length = site.channels.length = 0;

  const { sessionStorage } = first.context;
  const second = await site.openPage({ sessionStorage });
  await second.wasm.instantiate(program("a"));
  assert.equal((await second.update()).outcome, "current");
  assert.equal(second.reloads, 0);
  site.build(added);
  await site.tell();
  assert.match(second.lines.at(-1), applied);
  site.build(gone);
  await site.tell();
  assert.deepEqual([second.reloads, second.reasons], [1, ["Added is gone"]]);
});

// The same in a page that reloads in its own way, or does not.
test("a page that kept running hears again of a build it left", async () => {
  const site = new Site();
  const page = await open(site);
  page.keeps = true;
  await page.wasm.instantiate(program("a"));
  site.build({ App: { build: "b", from: "a", restart: "Added is gone" } });
  await page.update();
  site.build({ App: { build: "a" } });
  assert.equal((await page.update()).outcome, "applied");
  site.build({ App: { build: "b", from: "a", restart: "Added is gone" } });
  assert.equal((await page.update()).outcome, "reload");
  assert.deepEqual(page.reasons, ["Added is gone", "Added is gone"]);
});

test("an old file in a cache does not reload forever", async () => {
  const site = new Site();
  site.build({ App: { build: "a" } }, "another site");
  const page = await site.openPage();
  assert.equal(page.reloads, 1);
  const sessionStorage = page.context.sessionStorage;
  const again = await site.openPage({ sessionStorage });
  assert.equal(again.reloads, 0);
  const line = "NetWasm: the page reloaded for this build already, and a cache or a service worker may still serve an old file.";
  assert.equal(again.lines[0], line);
  assert.equal((await again.update()).outcome, "current");
  assert.deepEqual(again.lines, [line]);
});

// The page that loads again may find the next build already.
test("a page that reloads for one build and finds the next one reloads when that is taken back", async () => {
  const site = new Site();
  const first = await open(site);
  await first.wasm.instantiate(program("a"));
  const removed = { App: { build: "c", from: "a", restart: "Added is gone" } };
  site.build(removed);
  assert.equal((await first.update()).outcome, "reload");
  site.build({ App: { build: "b" } });
  const page = await site.openPage({ sessionStorage: first.context.sessionStorage });
  await page.wasm.instantiate(program("b"));
  site.build(removed);
  assert.equal((await page.update()).outcome, "reload");
  assert.equal(page.reloads, 1);
});

// An edit that is taken back by a patch leaves the page where it was, however often.
test("a method that goes back and forth reaches the page each time", async () => {
  const site = new Site();
  const page = await open(site);
  const { instance } = await page.wasm.instantiate(program("a"));
  const [there, back] = [{ App: { build: "b", from: "a", patch: patch(1) } }, { App: { build: "a", from: "b", patch: patch(2) } }];
  for (let round = 0; round < 3; round++) {
    site.build(there);
    await site.tell();
    assert.equal(last(instance), 1);
    site.build(back);
    await site.tell();
    assert.equal(last(instance), 2);
  }
  assert.equal(page.reloads, 0);
});

test("overlapping calls share one look", async () => {
  const site = new Site();
  const page = await open(site);
  const started = (await page.wasm.instantiate(program("a"))).instance;
  site.build({ App: { build: "b", from: "a", patch: patch(1) } });
  const before = site.requests.filter(request => request.includes(".json")).length;
  const { update } = page.context.netwasmHotReload;
  const first = update();
  await null;
  const calls = [first, update(), update(), update()];
  assert.deepEqual((await Promise.all(calls)).map(({ outcome }) => outcome), ["applied", "current", "current", "current"]);
  assert.equal(site.requests.filter(request => request.includes(".json")).length - before, 2);
  assert.equal(last(started), 1);
});

test("a page waits for a build that is still writing", async () => {
  const site = new Site();
  const page = await open(site);
  const started = (await page.wasm.instantiate(program("a"))).instance;
  const next = patch(1);
  site.build({ App: { build: "b", from: "a", patch: next } });
  const content = site.files.get("netwasm.hot-reload.json");
  // The patch of the build after it, then no files, a start page for what is missing, no server, and the whole build.
  const steps = [
    () => { site.files.clear(); },
    () => { site.fallback = "<!DOCTYPE html>"; },
    () => { site.down = true; },
    () => {
      site.down = false;
      site.files.set("App.wasm.patch.wasm", next).set("netwasm.hot-reload.json", content);
    },
  ];
  site.files.set("App.wasm.patch.wasm", patch(9));
  site.onWait = () => steps.shift()();
  assert.deepEqual(await page.update(), { outcome: "applied" });
  assert.equal(last(started), 1);
  assert.equal(steps.length, 0);
});

test("a page gives up on a build after 30 seconds", async () => {
  const site = new Site();
  const page = await open(site);
  site.files.clear();
  assert.deepEqual(await page.update(), { outcome: "reload", reason: "the site has had no whole build for 30 seconds" });
  assert.equal(site.time, 30_000);

  // The page that loads again reads a build. Once there is none for as long again, it reloads again.
  site.build({ App: { build: "a" } });
  const again = await site.openPage({ sessionStorage: page.context.sessionStorage });
  assert.equal(again.reloads, 0);
  site.files.clear();
  assert.equal((await again.update()).outcome, "reload");
  assert.equal(again.reloads, 1);

  // One that never read a build has nothing to reload for.
  const other = await site.openPage();
  while (other.lines.length === 0) await quiet();
  const reason = `the page cannot read ${folder}netwasm.hot-reload.json, so no edit reaches it`;
  assert.deepEqual(other.lines, [`NetWasm: ${reason}.`]);
  assert.equal(other.reloads, 0);
});

test("a page without a secure context takes edits too", async () => {
  const site = new Site();
  site.build({ App: { build: "a" } });
  const page = await site.openPage({ crypto: {} });
  const started = (await page.wasm.instantiate(program("a"))).instance;
  site.time++;
  site.build({ App: { build: "b", from: "a", patch: patch(1) } });
  assert.deepEqual(await page.update(), { outcome: "applied" });
  assert.equal(last(started), 1);
});

test("one page listens to the server for all", async () => {
  const site = new Site();
  const pages = [];
  for (let i = 0; i < 8; i++) pages.push(await open(site));
  const started = await Promise.all(pages.map(page => page.wasm.instantiate(program("a"))));
  assert.equal(site.streams.length, 1);
  site.build({ App: { build: "b", from: "a", patch: patch(1) } });
  await site.tell();
  assert.deepEqual(started.map(({ instance }) => last(instance)), Array(8).fill(1));
  // The stream opens again after the server was away: what it said meanwhile is read then.
  site.build({ App: { build: "c", from: "b", patch: patch(2) } });
  site.streams[0].onopen();
  await quiet();
  assert.deepEqual(started.map(({ instance }) => last(instance)), Array(8).fill(2));
  // The page that listened closes.
  site.streams.pop();
  site.waiting[1]();
  assert.equal(site.streams.length, 1);
});

test("a page listens again after a stream that ended for good", async () => {
  const site = new Site();
  const [first, second] = [await open(site), await open(site)];
  // A server that never had the stream is not asked again.
  await site.lose(2);
  assert.equal(site.streams.length, 0);
  site.waiting[1]();
  await site.lose(2);
  assert.equal(site.streams.length, 0);

  // The browser itself connects again while the stream is not closed. Any page knows of the stream once one has had it.
  site.waiting[0]();
  await site.tell();
  await site.lose(0);
  assert.equal(site.streams.length, 0);
  site.waiting[1]();
  const started = await Promise.all([first, second].map(page => page.wasm.instantiate(program("a"))));
  await site.lose(2);
  assert.equal(site.streams.length, 1);
  site.build({ App: { build: "b", from: "a", patch: patch(1) } });
  site.streams[0].onopen();
  await quiet();
  assert.deepEqual(started.map(({ instance }) => last(instance)), [1, 1]);
});

test("a page without locks listens while it is shown", async () => {
  const site = new Site();
  site.build({ App: { build: "a" } });
  const page = await site.openPage({ navigator: {} });
  assert.equal(site.streams.length, 1);
  page.context.document.visibilityState = "hidden";
  page.listeners.visibilitychange();
  assert.equal(site.streams.length, 0);
  page.context.document.visibilityState = "visible";
  page.listeners.visibilitychange();
  assert.equal(site.streams.length, 1);
  // Nor does it listen again when it was hidden meanwhile.
  await site.tell();
  site.onWait = () => {
    site.onWait = undefined;
    page.context.document.visibilityState = "hidden";
    page.listeners.visibilitychange();
  };
  await site.lose(2);
  assert.equal(site.streams.length, 0);
  page.context.document.visibilityState = "visible";
  page.listeners.visibilitychange();
  assert.equal(site.streams.length, 1);

  // A frame leaves it to the window it is in, unless that has no hot reload or is of another origin.
  await site.openPage({ navigator: {}, self: {}, top: { netwasmHotReload: {} } });
  assert.equal(site.streams.length, 1);
  await site.openPage({ navigator: {}, self: {}, top: {} });
  assert.equal(site.streams.length, 2);
  await site.openPage({ navigator: {}, self: {}, top: { get netwasmHotReload() { throw new Error("SecurityError"); } } });
  assert.equal(site.streams.length, 3);
  await site.openPage({ self: {}, top: { netwasmHotReload: {} } });
  assert.equal(site.waiting.length, 0);
});

test("a page says which policy hot reload needs", async () => {
  const site = new Site();
  const page = await open(site);
  const violate = (effectiveDirective, blockedURI) => page.listeners.securitypolicyviolation({ effectiveDirective, blockedURI });
  violate("img-src", `${folder}netwasm.hot-reload.json`);
  violate("connect-src", "http://localhost:5080/api");
  assert.deepEqual(page.lines, []);
  violate("connect-src", `${folder}netwasm.hot-reload.json?1`);
  violate("connect-src", `${folder}netwasm.hot-reload.events`);
  assert.deepEqual(page.lines, ["NetWasm: hot reload needs connect-src 'self' in the page's Content-Security-Policy."]);
  assert.equal((await page.update()).outcome, "current");
  assert.equal(page.lines.length, 1);
  // Some browsers throw where the policy blocks the stream.
  const EventSource = class { constructor() { throw new Error("SecurityError"); } };
  const strict = await site.openPage({ EventSource, navigator: {} });
  assert.deepEqual(strict.errors, []);
  assert.equal((await strict.update()).outcome, "current");
  strict.context.document.visibilityState = "hidden";
  strict.listeners.visibilitychange();
});

// Asks as a generated host does before it reads its program's module.
const takesLoadPatch = async place => {
  const pending = [];
  place.hears["netwasm-hot-reload-start"]({ program: "App.wasm", pending });
  return pending[0];
};

test("a host takes a load patch once the newest build is known", async () => {
  for (const place of ["openPage", "openWorker"]) {
    const site = new Site();
    const page = await site[place]();
    await assert.rejects(takesLoadPatch(page), { message: "App.wasm does not start: the site's newest build cannot be read." });
    site.build({ App: edited });
    assert.equal(await takesLoadPatch(page), true);
  }
});

test("a program starts from the whole module where a policy blocks hot reload", async () => {
  for (const place of ["openPage", "openWorker"]) {
    const site = new Site();
    const page = await site[place]();
    const violated = (page.listeners ?? page.hears).securitypolicyviolation;
    site.onWait = () => violated({ effectiveDirective: "connect-src", blockedURI: `${folder}netwasm.hot-reload.json` });
    assert.equal(await takesLoadPatch(page), false);
    assert.equal(last((await page.wasm.instantiate(program("c"))).instance), 0);
    assert.equal(page.reloads, 0);
    const owner = place === "openPage" ? "page" : "worker";
    assert.deepEqual(page.lines.filter(line => line.includes("Policy")), [`NetWasm: hot reload needs connect-src 'self' in the ${owner}'s Content-Security-Policy.`]);
  }
});

test("a host is told which imports of a build it lacks", async () => {
  const site = new Site();
  const { wasm, errors } = await open(site);
  const needs = (...sections) => new WebAssembly.Module(module(
    section(2, 2, ...text("wasi:random"), ...text("seed"), 3, 0x7f, 0, ...text("env"), ...text("size"), 3, 0x7f, 0), ...sections));
  const app = needs(custom("netwasm.hotreload.build", JSON.stringify({ program: "App", build: "a" })));

  await assert.rejects(wasm.instantiate(app, { env: { size: 1 } }));
  assert.throws(() => new wasm.Instance(app));
  await wasm.instantiate(app, { env: { size: 1 }, "wasi:random": { seed: 0 } });
  // Another build's failure is its own.
  await assert.rejects(wasm.instantiate(needs(), {}));
  await assert.rejects(wasm.instantiate(undefined));

  const told = names => `NetWasm: the app's host does not supply what the hot-reload build of App imports: ${names}. ` +
    "Supply it, or set the NetWasmHotReload property to false.";
  assert.deepEqual(errors, [told("wasi:random seed"), told("wasi:random seed, env size")]);
});
