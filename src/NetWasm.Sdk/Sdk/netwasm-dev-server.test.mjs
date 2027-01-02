// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import assert from "node:assert/strict";
import { spawn } from "node:child_process";
import { EventEmitter } from "node:events";
import { writeFileSync } from "node:fs";
import { chmod, mkdir, mkdtemp, open, readdir, readFile, readlink, rm, stat, writeFile } from "node:fs/promises";
import { createServer as createHttpServer, request } from "node:http";
import { createServer } from "node:net";
import { tmpdir } from "node:os";
import path from "node:path";
import { PassThrough } from "node:stream";
import test from "node:test";
import { fileURLToPath } from "node:url";

import {
  announceBuild, createSession, createSiteServer, DevServerError, launch, liveSession, parentOf, processHost, readSite, reloadPages, run, serveSession,
  sessionOwner, sessionStatePath,
} from "./netwasm-dev-server.mjs";

const command = fileURLToPath(new URL("./netwasm-serve.mjs", import.meta.url));
const token = "0123456789abcdef0123456789abcdef";
const pageScript = version => `<script src="/_netwasm/reload.js?version=${version}"></script>`;

// A site: its files where the build left them, and the map that names them.
async function withSite(action) {
  const root = await mkdtemp(path.join(tmpdir(), "netwasm-serve-"));
  try {
    await mkdir(path.join(root, "obj", "nested"), { recursive: true });
    await mkdir(path.join(root, "obj", "folder"), { recursive: true });
    await writeFile(path.join(root, "page.html"), "<!doctype html><p>page</p>");
    await writeFile(path.join(root, "obj", "Calc.mjs"), "export const value = 42;");
    await writeFile(path.join(root, "obj", "app.wasm"), Uint8Array.of(0, 0x61, 0x73, 0x6d));
    await writeFile(path.join(root, "obj", "data.BIN"), "bytes");
    await writeFile(path.join(root, "obj", "nested", "page.html"), "<p>nested</p>");
    const site = path.join(root, "site.json");
    await writeMap(site, {
      "index.html": path.join(root, "page.html"),
      "browser/Calc.mjs": path.join(root, "obj", "Calc.mjs"),
      "browser/app.wasm": path.join(root, "obj", "app.wasm"),
      "browser/data.BIN": path.join(root, "obj", "data.BIN"),
      "browser/nested/index.html": path.join(root, "obj", "nested", "page.html"),
      "browser/odd/index.html": path.join(root, "obj", "folder"),
      "browser/gone.js": path.join(root, "obj", "gone.js"),
    });
    return await action(site, root);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
}

const writeMap = (site, files) => writeFile(site, JSON.stringify({ version: 1, files }));

async function started(server) {
  await new Promise(resolve => server.listen(0, "127.0.0.1", resolve));
  return `http://127.0.0.1:${server.address().port}`;
}

const closed = server => new Promise(resolve => server.close(resolve));

async function until(condition, what, timeout = 5000) {
  for (const deadline = Date.now() + timeout; !(await condition());) {
    if (Date.now() > deadline) throw new Error(`timed out waiting for ${what}`);
    await new Promise(resolve => setTimeout(resolve, 20));
  }
}

const delay = milliseconds => new Promise(resolve => setTimeout(resolve, milliseconds));

// A process that owns a session until it is killed.
function owner() {
  return spawn(process.execPath, ["-e", "setInterval(() => {}, 1 << 30)"], { stdio: "ignore" });
}

async function killed(child) {
  if (child.exitCode !== null || child.signalCode !== null) return;
  const exited = new Promise(resolve => child.once("exit", resolve));
  child.kill("SIGKILL");
  await exited;
}

// A page's reload events, as they arrive.
function listen(response) {
  const page = { text: "" };
  (async () => {
    const decoder = new TextDecoder();
    for await (const chunk of response.body) page.text += decoder.decode(chunk, { stream: true });
  })().catch(() => {});
  return page;
}

const reloads = page => page.text.split("event: reload").length - 1;

const state = site => readFile(sessionStatePath(site), "utf8").then(JSON.parse, () => null);

const mapVersion = async site => Math.trunc((await stat(site)).mtimeMs);

const siteOf = async site => ({ path: path.resolve(site), files: await readSite(site) });

// Issue #140: dotnet run on a page project serves what it publishes.
test("serves the site's files with browser content types and no caching", async () => {
  await withSite(async site => {
    const server = createSiteServer(await siteOf(site));
    const origin = await started(server);
    try {
      const page = await fetch(origin + "/");
      assert.equal(page.status, 200);
      assert.equal(page.headers.get("content-type"), "text/html; charset=utf-8");
      assert.equal(page.headers.get("cache-control"), "no-store");
      assert.equal(await page.text(), "<!doctype html><p>page</p>");
      const module = await fetch(origin + "/browser/Calc.mjs");
      assert.equal(module.headers.get("content-type"), "text/javascript; charset=utf-8");
      assert.equal(await module.text(), "export const value = 42;");
      const wasm = await fetch(origin + "/browser/app.wasm");
      assert.equal(wasm.headers.get("content-type"), "application/wasm");
      assert.deepEqual(new Uint8Array(await wasm.arrayBuffer()), Uint8Array.of(0, 0x61, 0x73, 0x6d));
      assert.equal((await fetch(origin + "/browser/data.BIN")).headers.get("content-type"), "application/octet-stream");
      const head = await fetch(origin + "/browser/Calc.mjs", { method: "HEAD" });
      assert.equal(head.status, 200);
      assert.equal(head.headers.get("content-length"), "24");
      assert.equal(await head.text(), "");

      const directory = await fetch(origin + "/browser/nested", { redirect: "manual" });
      assert.equal(directory.status, 301);
      assert.equal(directory.headers.get("location"), "/browser/nested/");
      assert.equal(await (await fetch(origin + "/browser/nested/")).text(), "<p>nested</p>");
      assert.equal((await fetch(origin + "/_netwasm/session")).status, 404);
    } finally {
      await closed(server);
    }
  });
});

test("serves only what the map names, and only reads", async () => {
  await withSite(async site => {
    const server = createSiteServer(await siteOf(site));
    const origin = await started(server);
    try {
      for (const url of ["/missing.mjs", "/browser/", "/browser/odd/", "/browser/gone.js", "/..%2fsite.json",
        "/%2e%2e/page.html", "/browser%00.mjs", "/index"]) {
        assert.equal((await fetch(origin + url)).status, 404, url);
      }
      assert.equal((await fetch(origin + "/%E0%A4%A")).status, 400);
      const post = await fetch(origin + "/", { method: "POST", body: "x" });
      assert.equal(post.status, 405);
      assert.equal(post.headers.get("allow"), "GET, HEAD");
    } finally {
      await closed(server);
    }
  });
});

test("a file that cannot be read ends its own answer only", { skip: process.platform !== "linux" }, async () => {
  await withSite(async (site, root) => {
    const locked = path.join(root, "locked.css");
    await writeFile(locked, "text");
    await chmod(locked, 0);
    // The first cannot be opened, except by root; the second opens, and reading it fails.
    await writeMap(site, { "index.html": path.join(root, "page.html"), "locked.css": locked, "unreadable": "/proc/self/mem" });
    const server = createSiteServer(await siteOf(site));
    const origin = await started(server);
    try {
      assert.equal((await fetch(origin + "/locked.css")).status, process.getuid() === 0 ? 200 : 404);
      await fetch(origin + "/unreadable").then(answer => answer.arrayBuffer()).catch(() => {});
      assert.equal((await fetch(origin + "/")).status, 200);
    } finally {
      server.closeAllConnections();
      await closed(server);
    }
  });
});

// Newer versions of Node.js end the process when they collect a file that nobody closed.
test("a page that leaves before its answer leaves no file open", async context => {
  await withSite(async (site, root) => {
    await writeFile(path.join(root, "large.bin"), Buffer.alloc(1024 * 1024));
    await writeMap(site, { "large.bin": path.join(root, "large.bin") });
    const server = createSiteServer(await siteOf(site));
    const origin = await started(server);
    // Held here, a file is not collected.
    const files = [];
    const one = await open(site);
    const { createReadStream } = Object.getPrototypeOf(one);
    await one.close();
    context.mock.method(Object.getPrototypeOf(one), "createReadStream", function (...options) {
      files.push(this);
      return createReadStream.apply(this, options);
    });
    try {
      for (let count = 0; count < 200; count++) {
        await new Promise(resolve => {
          const asked = request(origin + "/large.bin").on("error", () => {}).on("close", resolve);
          asked.end(() => setTimeout(() => asked.destroy(), count % 4));
        });
      }
      assert.notEqual(files.length, 0);
      await until(() => files.every(file => file.fd === -1), "the files to close");
    } finally {
      server.closeAllConnections();
      await closed(server);
    }
  });
});

test("a file that fails to close ends no server", async context => {
  await withSite(async site => {
    const one = await open(site);
    const { createReadStream } = Object.getPrototypeOf(one);
    await one.close();
    // Each file closes, and then says that it failed.
    let failed = 0;
    context.mock.method(Object.getPrototypeOf(one), "createReadStream", function (...options) {
      const { close } = this;
      this.close = async () => {
        await close();
        failed++;
        throw new Error("EIO: i/o error, close");
      };
      return createReadStream.apply(this, options);
    });
    const server = createSiteServer(await siteOf(site));
    const origin = await started(server);
    try {
      for (let count = 0; count < 2; count++) {
        assert.equal(await (await fetch(origin + "/")).text(), "<!doctype html><p>page</p>");
        await until(() => failed > count, "a file to fail");
        await delay(20);
      }
    } finally {
      server.closeAllConnections();
      await closed(server);
    }
  });
});

test("a page that leaves during an answer leaves no file open", { skip: process.platform !== "linux" }, async () => {
  await withSite(async (site, root) => {
    const large = path.join(root, "large.bin");
    await writeFile(large, Buffer.alloc(64 * 1024 * 1024));
    await writeMap(site, { "large.bin": large });
    const server = createSiteServer(await siteOf(site));
    const origin = await started(server);
    const isOpen = async () => (await Promise.all((await readdir("/proc/self/fd"))
      .map(file => readlink(`/proc/self/fd/${file}`).catch(() => "")))).includes(large);
    try {
      await new Promise((resolve, reject) => {
        const asked = request(origin + "/large.bin", answer => answer.once("data", async () => {
          const during = await isOpen();
          asked.destroy();
          if (during) resolve();
          else reject(new Error("the file was not open during the answer"));
        }));
        asked.on("error", () => {});
        asked.end();
      });
      await until(async () => !await isOpen(), "the file to close");
    } finally {
      server.closeAllConnections();
      await closed(server);
    }
  });
});

test("reads a site's map", async () => {
  await withSite(async (site, root) => {
    assert.equal((await readSite(site)).get("browser/Calc.mjs"), path.join(root, "obj", "Calc.mjs"));
    for (const value of [null, {}, { files: null }, { files: [] }, { files: { a: 1 } }]) {
      await writeFile(site, JSON.stringify(value));
      await assert.rejects(readSite(site), /is not a site map/u, JSON.stringify(value));
    }
  });
});

test("a session's pages listen for reloads and processes join it", async () => {
  await withSite(async (site, root) => {
    await writeFile(path.join(root, "head.html"), "<html><HEAD><title>t</title></HEAD><body></body></html>");
    await writeFile(path.join(root, "bare.html"), "<header>bare</header>");
    await writeMap(site, { "index.html": path.join(root, "page.html"), "head.html": path.join(root, "head.html"),
      "bare.html": path.join(root, "bare.html"), "app.wasm": path.join(root, "obj", "app.wasm"),
      "browser/Calc.mjs": path.join(root, "obj", "Calc.mjs") });
    const session = createSession(token);
    const served = await siteOf(site);
    const server = createSiteServer(served, session);
    const origin = await started(server);
    try {
      assert.equal(await (await fetch(origin + "/")).text(), `<!doctype html>${pageScript(0)}<p>page</p>`);
      assert.equal(await (await fetch(origin + "/head.html")).text(),
        `<html><HEAD>${pageScript(0)}<title>t</title></HEAD><body></body></html>`);
      assert.equal(await (await fetch(origin + "/bare.html")).text(), pageScript(0) + "<header>bare</header>");
      const head = await fetch(origin + "/", { method: "HEAD" });
      assert.equal(head.headers.get("content-length"), String(Buffer.byteLength(`<!doctype html>${pageScript(0)}<p>page</p>`)));
      assert.equal(head.headers.get("cache-control"), "no-store");
      assert.equal(await head.text(), "");
      assert.equal(await (await fetch(origin + "/browser/Calc.mjs")).text(), "export const value = 42;");
      const script = await fetch(origin + "/_netwasm/reload.js?version=0");
      assert.equal(script.headers.get("content-type"), "text/javascript; charset=utf-8");
      assert.match(await script.text(), /new EventSource/u);

      assert.deepEqual(await (await fetch(origin + "/_netwasm/session")).json(), { token, site: served.path });
      assert.equal((await fetch(origin + "/_netwasm/owners", { method: "POST", body: "123" })).status, 204);
      for (const body of ["x", "0", "12345678901", ""]) {
        assert.equal((await fetch(origin + "/_netwasm/owners", { method: "POST", body })).status, 400, body);
      }
      assert.deepEqual([...session.owners], [123]);
      for (const [method, url] of [["GET", "/_netwasm/owners"], ["POST", "/_netwasm/session"], ["GET", "/_netwasm/other"]]) {
        assert.equal((await fetch(origin + url, { method })).status, 404, url);
      }

      const leave = new AbortController();
      const events = await fetch(origin + "/_netwasm/events", { signal: leave.signal });
      assert.equal(events.headers.get("content-type"), "text/event-stream");
      const page = listen(events);
      await until(() => page.text.includes(": connected"), "the page to connect");
      reloadPages(session);
      await until(() => reloads(page) === 1, "a reload");
      session.version = 7;
      leave.abort();
      await until(() => session.pages.size === 0, "the page to leave");
      // A page of another version of the site loads again.
      for (const [url, stale] of [["?version=7", false], ["?version=6", true]]) {
        const leaving = new AbortController();
        const again = listen(await fetch(origin + "/_netwasm/events" + url, { signal: leaving.signal }));
        await until(() => again.text.includes(": connected"), "the page to connect again");
        await delay(50);
        assert.equal(reloads(again), stale ? 1 : 0, url);
        leaving.abort();
      }
    } finally {
      server.closeAllConnections();
      await closed(server);
    }
  });
});

test("a site with hot reload keeps its pages, which listen for builds", async () => {
  await withSite(async (site, root) => {
    await writeMap(site, { "index.html": path.join(root, "page.html"), "browser/netwasm.hot-reload.mjs": path.join(root, "obj", "Calc.mjs") });
    const session = createSession(token);
    const server = createSiteServer(await siteOf(site), session);
    const origin = await started(server);
    try {
      assert.equal(await (await fetch(origin + "/")).text(), "<!doctype html><p>page</p>");
      const leave = new AbortController();
      const events = await fetch(origin + "/browser/netwasm.hot-reload.events", { signal: leave.signal });
      assert.equal(events.headers.get("content-type"), "text/event-stream");
      assert.equal(events.headers.get("cache-control"), "no-store");
      const page = listen(events);
      await until(() => page.text.includes(": connected"), "the page to connect");
      reloadPages(session);
      announceBuild(session);
      await until(() => page.text.endsWith("\n\ndata:\n\n"), "a build");
      assert.equal(reloads(page), 0);
      leave.abort();
      await until(() => session.hotPages.size === 0, "the page to leave");
      assert.equal((await fetch(origin + "/browser/netwasm.hot-reload.events", { method: "HEAD" })).status, 404);
    } finally {
      server.closeAllConnections();
      await closed(server);
    }
  });
});

test("a session tells the pages of a site with hot reload once its record is written", async () => {
  await withSite(async (site, root) => {
    const process_ = owner();
    try {
      const wasm = path.join(root, "obj", "app.wasm");
      const record = path.join(root, "obj", "netwasm.hot-reload.json");
      const files = { "index.html": path.join(root, "page.html"), "app.wasm": wasm };
      await writeMap(site, files);
      const handle = await serveSession({ site, port: 0, owner: process_.pid, token }, processHost);
      const origin = `http://127.0.0.1:${handle.port}`;
      const plain = listen(await fetch(origin + "/_netwasm/events"));
      const hot = listen(await fetch(origin + "/netwasm.hot-reload.events"));
      await until(() => plain.text.includes(": connected") && hot.text.includes(": connected"), "the pages to connect");
      const builds = () => hot.text.split("data:").length - 1;

      // The map comes first, with the record of the build before it or none.
      Object.assign(files, { "netwasm.hot-reload.mjs": path.join(root, "obj", "Calc.mjs"), "netwasm.hot-reload.json": record });
      await writeMap(site, files);
      await until(() => reloads(plain) === 1, "the page without hot reload to load again");
      assert.equal(builds(), 0);
      await writeFile(record, "{}");
      await until(() => builds() === 1, "the first build");

      // A build that writes both again tells of itself once, and one that writes only the map does not.
      await delay(20);
      await writeFile(wasm, "edited");
      await writeMap(site, files);
      await delay(400);
      assert.equal(builds(), 1);
      await writeFile(record, "{ }");
      await until(() => builds() === 2, "the second build");
      await handle.stop();
    } finally {
      await killed(process_);
    }
  });
});

test("a module that lacks edits is served to who can add them, and to others once it is whole", async () => {
  await withSite(async (site, root) => {
    const process_ = owner();
    try {
      const wasm = path.join(root, "obj", "app.wasm");
      const files = { "index.html": path.join(root, "page.html"), "app.wasm": wasm };
      const lacking = { ...files, "app.wasm.load.wasm": path.join(root, "page.html") };
      await writeFile(wasm, "old");
      await writeMap(site, lacking);
      const serve = async watched => {
        const host = { ...processHost, environment: { DOTNET_WATCH: watched } };
        const handle = await serveSession({ site, port: 0, owner: process_.pid, token }, host);
        return { handle, get: async (query, headers = {}) => await fetch(`http://127.0.0.1:${handle.port}/app.wasm${query}`, { headers }) };
      };
      // The site of edits without a build names the patch before there is one.
      const early = path.join(root, "obj", "app.wasm.load.wasm");
      await writeMap(site, { ...files, "app.wasm.load.wasm": early });
      const unedited = await serve("1");
      for (const query of ["", "?load-patch"]) assert.equal(await (await unedited.get(query)).text(), "old");
      assert.equal((await unedited.get("", { "sec-fetch-site": "cross-site" })).status, 200);
      await assert.rejects(stat(`${site}.whole`), { code: "ENOENT" });
      await unedited.handle.stop();
      await writeMap(site, lacking);
      const watched = await serve("1");
      assert.equal(await (await watched.get("?load-patch")).text(), "old");
      assert.equal((await state(site)).loadPatches, true);
      // Another site's request starts no build, and is answered at once.
      for (const from of ["cross-site", "same-site"]) {
        assert.equal((await watched.get("", { "sec-fetch-site": from })).status, 503);
        await assert.rejects(stat(`${site}.whole`), { code: "ENOENT" });
      }
      // Where the request for a build cannot be written, this answer only is an error.
      await mkdir(`${site}.whole`);
      assert.equal((await watched.get("")).status, 503);
      assert.equal(await (await watched.get("?load-patch")).text(), "old");
      await rm(`${site}.whole`, { recursive: true });
      let answer = null;
      const waiting = watched.get("", { "sec-fetch-site": "same-origin" }).then(async response => { answer = await response.text(); });
      await until(() => stat(`${site}.whole`).then(() => true, () => false), "the whole module to be asked for");
      assert.equal(answer, null);
      await writeFile(wasm, "whole");
      await writeMap(site, files);
      await waiting;
      assert.equal(answer, "whole");
      await watched.handle.stop();
      await assert.rejects(stat(`${site}.whole`), { code: "ENOENT" });

      // Nobody builds the site of dotnet run again.
      await writeMap(site, lacking);
      const run_ = await serve("0");
      const refused = await run_.get("");
      assert.equal(refused.status, 503);
      assert.match(await refused.text(), /^app\.wasm lacks the edits since it was last built whole\. Build the project/u);
      await run_.handle.stop();
    } finally {
      await killed(process_);
    }
  });
});

test("a session leaves its pages alone when a build changes nothing", async () => {
  await withSite(async (site, root) => {
    const process_ = owner();
    try {
      const files = { "index.html": path.join(root, "page.html") };
      await writeMap(site, files);
      const handle = await serveSession({ site, port: 0, owner: process_.pid, token }, processHost);
      const page = listen(await fetch(`http://127.0.0.1:${handle.port}/_netwasm/events`));
      await until(() => page.text.includes(": connected"), "the page to connect");
      const served = handle.session.version;
      await delay(20);
      await writeMap(site, files);
      await delay(400);
      assert.equal(handle.session.version, served);
      assert.equal(reloads(page), 0);
      await writeFile(path.join(root, "page.html"), "<p>other</p>");
      await writeMap(site, files);
      await until(() => reloads(page) === 1, "the reload");
      assert.notEqual(handle.session.version, served);
      await handle.stop();
    } finally {
      await killed(process_);
    }
  });
});

test("a session serves until every process that joined has exited, and reloads its pages when the build maps the site again", async () => {
  await withSite(async (site, root) => {
    const first = owner();
    try {
      const handle = await serveSession({ site, port: 0, owner: first.pid, token }, processHost);
      assert.deepEqual(await state(site), { token, port: handle.port, pid: process.pid, loadPatches: false, edits: false, owner: first.pid });
      assert.deepEqual(await liveSession(site), await state(site));
      const origin = `http://127.0.0.1:${handle.port}`;
      const page = listen(await fetch(origin + "/_netwasm/events"));
      await until(() => page.text.includes(": connected"), "the page to connect");

      // The build maps the site again: the new map is served and the pages reload.
      await writeFile(path.join(root, "late.js"), "late");
      await writeMap(site, { "index.html": path.join(root, "page.html"), "late.js": path.join(root, "late.js") });
      await until(() => reloads(page) === 1, "a reload after the build");
      assert.equal(await (await fetch(origin + "/late.js")).text(), "late");
      assert.equal((await fetch(origin + "/browser/Calc.mjs")).status, 404);
      // A map that does not read, one whose time stays, or none, reloads nothing.
      await writeFile(site, "{");
      await delay(400);
      await chmod(site, 0o600);
      await delay(400);
      await rm(site);
      await delay(400);
      assert.equal(reloads(page), 1);
      assert.equal(await (await fetch(origin + "/late.js")).text(), "late");

      // A second process joins; the session lasts until both have exited.
      const second = owner();
      try {
        assert.equal((await fetch(origin + "/_netwasm/owners", { method: "POST", body: String(second.pid) })).status, 204);
        await killed(first);
        await delay(600);
        assert.equal((await fetch(origin + "/_netwasm/session")).status, 200);
      } finally {
        await killed(second);
      }
      await handle.done;
      assert.equal(await state(site), null);
      await assert.rejects(fetch(origin + "/"));
      assert.equal(await liveSession(site), null);
    } finally {
      await killed(first);
    }

    // A session leaves state that another session wrote, and none.
    await writeMap(site, { "index.html": path.join(root, "page.html") });
    for (const replace of [file => writeFile(file, JSON.stringify({ token: "f".repeat(32), port: 1 })), file => rm(file)]) {
      const process_ = owner();
      const handle = await serveSession({ site, port: 0, owner: process_.pid, token }, processHost);
      await replace(sessionStatePath(site));
      const kept = await state(site);
      await killed(process_);
      await handle.done;
      assert.deepEqual(await state(site), kept);
    }
    await rm(sessionStatePath(site), { force: true });
  });
});

test("a session listens on the requested port, 5080 by default or a free one when it is taken", async () => {
  await withSite(async site => {
    const process_ = owner();
    const blocker = createServer();
    await new Promise(resolve => blocker.listen(0, "127.0.0.1", resolve));
    const taken = blocker.address().port;
    try {
      await assert.rejects(serveSession({ site, port: taken, owner: process_.pid, token }, processHost), { code: "EADDRINUSE" });
      const failed = await state(site);
      assert.equal(failed.token, token);
      assert.match(failed.error, /^the development server cannot listen: .*EADDRINUSE/u);

      const fallback = await serveSession({ site, port: null, owner: process_.pid, token }, processHost);
      const second = await serveSession({ site, port: null, owner: process_.pid, token }, processHost);
      assert.notEqual(second.port, fallback.port);
      assert.equal(second.server.address().address, "127.0.0.1");
      await second.stop();
      await fallback.stop();
    } finally {
      await closed(blocker);
      await killed(process_);
    }
  });
});

// The launcher runs the session's detach and server steps through the host; here they run in
// this process.
function inProcessHost(parent, overrides = {}) {
  const host = {
    environment: {},
    parent,
    platform: process.platform,
    alive: processHost.alive,
    startup: 15000,
    look: 20,
    started: [],
    start: (file, arguments_) => {
      host.started.push(arguments_[1]);
      run(arguments_.slice(1), () => {}, host).catch(() => {});
    },
    ...overrides,
  };
  return host;
}

test("a launcher starts a session over the site, or joins the live one", async () => {
  await withSite(async (site, root) => {
    const first = owner();
    const second = owner();
    try {
      const lines = [];
      const host = inProcessHost(first.pid);
      assert.equal(await run(["--site", site, "--port", "0"], line => lines.push(line), host), true);
      assert.deepEqual(host.started, ["--detach", "--server"]);
      const launched = await state(site);
      assert.deepEqual(lines, [`Now listening on: http://localhost:${launched.port}/`, `Serving ${site}. Press Ctrl+C to stop.`]);
      assert.equal(await (await fetch(`http://127.0.0.1:${launched.port}/`)).text(), `<!doctype html>${pageScript(await mapVersion(site))}<p>page</p>`);

      // The live session: the launcher joins it.
      const joining = inProcessHost(second.pid);
      assert.deepEqual(await launch({ site, port: 0 }, joining, second.pid), launched);
      assert.deepEqual(joining.started, []);
      await killed(first);
      await delay(600);
      assert.deepEqual(await liveSession(site), launched);
      await killed(second);
      await until(async () => (await state(site)) === null, "the session to end");

      // A site the build has not mapped, a map that does not read, and a map without a page.
      const lone = inProcessHost(process.pid);
      await assert.rejects(launch({ site: path.join(root, "missing.json"), port: 0 }, lone, process.pid), /is missing: dotnet run serves/u);
      await assert.rejects(launch({ site: path.join(root, "obj"), port: 0 }, lone, process.pid), { code: "EISDIR" });
      await writeMap(site, { "browser/app.wasm": path.join(root, "obj", "app.wasm") });
      await assert.rejects(launch({ site, port: 0 }, lone, process.pid), /NWSDK052: dotnet run serves the page/u);
      assert.deepEqual(lone.started, []);
    } finally {
      await killed(first);
      await killed(second);
    }
  });
});

test("under dotnet watch, the launcher ends once a file of the site changes", async () => {
  await withSite(async (site, root) => {
    const watch = owner();
    try {
      const page = path.join(root, "page.html");
      const request = `${site}.request`;
      const host = inProcessHost(process.pid);
      // The owner is what runs the parent, here the process of the test.
      Object.assign(host, { environment: { DOTNET_WATCH: "1" }, directory: root, readText: async () => `1 (dotnet) S ${watch.pid} 1`, platform: "linux" });
      // Without a list of its files, as the build of another NetWasm writes none, it waits.
      assert.equal(await run(["--site", site, "--port", "0"], () => {}, host), true);

      await writeFile(`${site}.sources`, page);
      const lines = [];
      const launcher = run(["--site", site, "--port", "0"], line => lines.push(line), host);
      await until(() => lines.length === 2, "the launcher to listen");
      await delay(300);
      await writeFile(page, "<p>edited</p>");
      assert.equal(await launcher, false);
      assert.equal(lines[2], "NetWasm: page.html changed. Building the site again.");

      // The build lists the files again. Then someone asks for a whole module, and dotnet watch builds for that too.
      await delay(20);
      await writeFile(`${site}.sources`, page);
      const second = run(["--site", site, "--port", "0"], line => lines.push(line), host);
      await until(() => lines.length === 5, "the second launcher to listen");
      await delay(300);
      await writeFile(`${site}.whole`, "browser/app.wasm");
      assert.equal(await second, false);
      assert.equal(lines[5], "NetWasm: browser/app.wasm was requested as a whole module. Building it with all edits, now and after each edit.");
      // The file that names it can be empty while it is written, and gone or something else by the time it is read.
      for (const change of [() => writeFile(`${site}.whole`, ""), () => rm(`${site}.whole`).then(() => mkdir(`${site}.whole`))]) {
        await delay(20);
        await writeFile(`${site}.sources`, page);
        const count = lines.length;
        const next = run(["--site", site, "--port", "0"], line => lines.push(line), host);
        await until(() => lines.length === count + 2, "the next launcher to listen");
        await delay(300);
        await change();
        assert.equal(await next, false);
        assert.equal(lines.at(-1), "NetWasm: A program was requested as a whole module. Building it with all edits, now and after each edit.");
      }
      await rm(`${site}.whole`, { recursive: true });

      // The session goes on, and asks until the build has begun.
      const asked = (await stat(request)).mtimeMs;
      await until(async () => (await stat(request)).mtimeMs !== asked, "the request to be repeated");
      await rm(request);
      assert.notEqual(await liveSession(site), null);
    } finally {
      await killed(watch);
    }
    await until(async () => (await state(site)) === null, "the session to end");
  });
});

// Stands in for the process of the C# compiler, which is never asked here.
function editor() {
  const child = new EventEmitter();
  return Object.assign(child, { stdin: new PassThrough(), stdout: new PassThrough() });
}

test("the edits of C# files belong to the session, and the launcher says what comes of them", async () => {
  await withSite(async (site, root) => {
    const watch = owner();
    try {
      const host = inProcessHost(process.pid);
      const editors = [];
      Object.assign(host, {
        environment: { DOTNET_WATCH: "1" }, directory: root, readText: async () => `1 (dotnet) S ${watch.pid} 1`, platform: "linux",
        edit: files => { editors.push({ files, child: editor() }); return editors.at(-1).child; },
      });
      const [edits, lines, source] = [path.join(root, "edits"), [], path.join(root, "a.cs")];
      const options = ["--site", site, "--port", "0", "--edits", edits, "--editor", "/p/edits.dll", "--compiler", "/sdk/csc.json", "--dotnet", "/sdk/dotnet"];
      await mkdir(edits);
      await writeFile(source, "one");
      await writeFile(`${site}.compiling`, source);
      await writeFile(path.join(edits, "one.build"), "");
      await writeFile(path.join(edits, "fast-edit.json"), JSON.stringify({ Identity: "one", Folders: [], OwnFolder: root, Variables: { Names: [] } }));
      await writeFile(`${site}.sources`, path.join(root, "page.html"));

      const launcher = run(options, line => lines.push(line), host);
      await until(() => editors.length === 1, "the process");
      assert.deepEqual(editors[0].files, { directory: root, folder: edits, program: path.resolve("/p/edits.dll"), compiler: path.resolve("/sdk/csc.json"), dotnet: path.resolve("/sdk/dotnet") });
      assert.equal((await state(site)).edits, true);
      const { stdout } = editors[0].child;
      stdout.write('{"kind":"Loading","needsBuild":false,"lines":[]}\n');
      stdout.write('{"kind":"Ready","needsBuild":false,"lines":[]}\n');
      await delay(200);
      stdout.write('{"kind":"Edit","needsBuild":false,"lines":["a.cs(1,1): warning CS0168: x"]}\n');
      await until(() => lines.includes("a.cs(1,1): warning CS0168: x"), "the warning");
      // The launcher does not end for a file that the session's server looks after.
      await writeFile(source, "two");
      await delay(400);
      assert.equal(lines.length, 3);
      stdout.write('{"kind":"Build","needsBuild":true,"lines":["A definition\\u001b[2J changed."]}\n');
      assert.equal(await launcher, false);
      assert.equal(lines.at(-1), "NetWasm: A definition\ufffd[2J changed. Building the site.");
    } finally {
      await killed(watch);
    }
    await until(async () => (await state(site)) === null, "the session to end");
  });
});

test("a launcher starts the server again when only that one has ended", async () => {
  await withSite(async (site, root) => {
    const watch = owner();
    const lines = [];
    const host = inProcessHost(process.pid);
    Object.assign(host, { environment: { DOTNET_WATCH: "1" }, directory: root, readText: async () => `1 (dotnet) S ${watch.pid} 1`, platform: "linux", start: processHost.start });
    await writeFile(`${site}.sources`, path.join(root, "page.html"));
    const launcher = run(["--site", site, "--port", "0"], line => lines.push(line), host);
    await until(() => lines.length === 2, "the launcher to listen");
    const first = await state(site);
    assert.equal(first.owner, watch.pid);
    process.kill(first.pid, "SIGKILL");
    await until(() => lines.length === 3, "the next server");
    const next = await state(site);
    assert.notEqual(next.pid, first.pid);
    assert.equal(lines[2], `NetWasm: The development server had ended. It runs again on http://localhost:${next.port}/`);
    assert.equal((await fetch(`http://127.0.0.1:${next.port}/`)).status, 200);

    // Without its owner the session is over, and no server starts for nobody.
    await killed(watch);
    await until(() => !processHost.alive(next.pid), "the server to end");
    await delay(200);
    assert.equal(lines.length, 3);
    await writeFile(`${site}.needed`, "1 Enough.");
    assert.equal(await launcher, false);
  });
});

test("a C# file saved while no server ran is built", async () => {
  await withSite(async (site, root) => {
    for (const signal of ["SIGKILL", "SIGTERM"]) {
      const watch = owner();
      try {
        const lines = [];
        const host = inProcessHost(process.pid);
        Object.assign(host, { environment: { DOTNET_WATCH: "1" }, directory: root, readText: async () => `1 (dotnet) S ${watch.pid} 1`, platform: "linux", start: processHost.start });
        await writeFile(`${site}.sources`, path.join(root, "page.html"));
        await rm(`${site}.needed`, { force: true });
        await rm(`${site}.request`, { force: true });
        const launcher = run(["--site", site, "--port", "0", "--edits", path.join(root, "edits"), "--editor", path.join(root, "edits.dll"),
          "--compiler", path.join(root, "csc.json"), "--dotnet", process.execPath], line => lines.push(line), host);
        await until(() => lines.length === 2, "the launcher to listen");
        process.kill((await state(site)).pid, signal);
        assert.equal(await launcher, false);
        assert.match(lines[2], /^NetWasm: The development server had ended\. It runs again /u);
        assert.equal(lines[3], "NetWasm: Nobody saw the C# files for a moment. Building the site.");
        assert.ok((await stat(`${site}.request`)).isFile());
      } finally {
        await killed(watch);
      }
      await until(async () => (await state(site)) === null, "the session to end");
    }
  });
});

test("a launcher that cannot start the server again says so", async () => {
  await withSite(async (site, root) => {
    const watch = owner();
    try {
      const host = inProcessHost(process.pid);
      Object.assign(host, { environment: { DOTNET_WATCH: "1" }, directory: root, readText: async () => `1 (dotnet) S ${watch.pid} 1`, platform: "linux", start: processHost.start });
      await writeFile(`${site}.sources`, path.join(root, "page.html"));
      const lines = [];
      const launcher = run(["--site", site, "--port", "0"], line => lines.push(line), host);
      await until(() => lines.length === 2, "the launcher to listen");
      Object.assign(host, { start: () => {}, startup: 50 });
      process.kill((await state(site)).pid, "SIGKILL");
      await assert.rejects(launcher, /the development server did not start/u);
    } finally {
      await killed(watch);
    }
  });
});

test("without dotnet watch there are no edits", async () => {
  await withSite(async (site, root) => {
    const running = owner();
    try {
      let count = 0;
      const host = inProcessHost(running.pid, { directory: root, edit: () => { count++; return editor(); } });
      await writeFile(path.join(root, "fast-edit.json"), JSON.stringify({ Identity: "one", Folders: [], OwnFolder: root, Variables: { Names: [] } }));
      await writeFile(path.join(root, "one.build"), "");
      assert.equal(await run(["--site", site, "--port", "0", "--edits", root, "--editor", "e", "--compiler", "c", "--dotnet", "d"], () => {}, host), true);
      assert.equal((await state(site)).edits, false);
      await delay(200);
      assert.equal(count, 0);
    } finally {
      await killed(running);
    }
    await until(async () => (await state(site)) === null, "the session to end");
  });
});

test("where the session does not look after C# files, the launcher does", async () => {
  await withSite(async (site, root) => {
    const watch = owner();
    try {
      const host = inProcessHost(process.pid);
      Object.assign(host, { environment: { DOTNET_WATCH: "1" }, directory: root, readText: async () => `1 (dotnet) S ${watch.pid} 1`, platform: "linux" });
      const source = path.join(root, "a.cs");
      await writeFile(source, "one");
      await writeFile(`${site}.compiling`, source);
      // The first build made no edits.
      assert.equal(await run(["--site", site, "--port", "0"], () => {}, host), true);
      assert.equal((await state(site)).edits, false);
      await writeFile(`${site}.sources`, path.join(root, "page.html"));
      const lines = [];
      const launcher = run(["--site", site, "--port", "0", "--edits", root, "--editor", "e", "--compiler", "c", "--dotnet", "d"], line => lines.push(line), host);
      await until(() => lines.length === 2, "the launcher to listen");
      await delay(500);
      assert.equal(lines.length, 2);
      await writeFile(source, "two");
      assert.equal(await launcher, false);
      assert.equal(lines.at(-1), "NetWasm: a.cs changed. Building the site again.");
    } finally {
      await killed(watch);
    }
    await until(async () => (await state(site)) === null, "the session to end");
  });
});

test("a launcher reports a session that cannot start or join", async () => {
  await withSite(async (site, root) => {
    // The server reports why it cannot listen.
    const failing = inProcessHost(process.pid, {
      // Written before the launcher looks: a real server renames a finished file into place.
      start: (file, arguments_) => writeFileSync(sessionStatePath(site),
        JSON.stringify({ token: arguments_[arguments_.indexOf("--token") + 1], error: "the development server cannot listen" })),
    });
    await assert.rejects(launch({ site, port: null }, failing, process.pid), /cannot listen/u);
    // A server that never starts.
    await assert.rejects(launch({ site, port: 0 }, inProcessHost(process.pid, { start: () => {}, startup: 200 }), process.pid),
      /did not start/u);

    // A server for another site, or another session's, is not this site's session; one that
    // refuses the launcher cannot be joined.
    const other = path.join(root, "other.json");
    await writeMap(other, {});
    const otherServer = createSiteServer(await siteOf(other), createSession(token));
    await started(otherServer);
    const refusing = createHttpServer((request, response) => {
      if (request.url === "/_netwasm/session") response.end(JSON.stringify({ token, site: path.resolve(site) }));
      else response.writeHead(500).end();
    });
    await started(refusing);
    try {
      await writeFile(sessionStatePath(site), JSON.stringify({ token, port: otherServer.address().port }));
      assert.equal(await liveSession(site), null);
      await writeFile(sessionStatePath(site), JSON.stringify({ token: "f".repeat(32), port: refusing.address().port }));
      assert.equal(await liveSession(site), null);
      await writeFile(sessionStatePath(site), JSON.stringify({ token, port: refusing.address().port }));
      await assert.rejects(launch({ site, port: 0 }, inProcessHost(process.pid), process.pid), /refused to join the session/u);
    } finally {
      await closed(otherServer);
      await closed(refusing);
    }
  });
});

test("the session belongs to dotnet run, or to the dotnet watch that runs it", async () => {
  const linux = status => ({ platform: "linux", readText: async file => {
    assert.equal(file, "/proc/41/stat");
    return status;
  } });
  assert.equal(await sessionOwner({ environment: {}, parent: 41 }), 41);
  assert.equal(await sessionOwner({ environment: { DOTNET_WATCH: "1" }, parent: 41, ...linux("41 (dotnet) S 7 41 41 0") }), 7);
  assert.equal(await sessionOwner({ environment: { DOTNET_WATCH: "1" }, parent: 41, ...linux("41 (x) S 0 1") }), 41);
  assert.equal(await parentOf(41, linux("41 (a ) b) S 9 1 1")), 9);
  const ran = [];
  const runner = (platform, output) => ({ platform, run: async (file, arguments_) => {
    ran.push([file, ...arguments_].join(" "));
    return output;
  } });
  assert.equal(await parentOf(41, runner("win32", "12\r\n")), 12);
  assert.equal(await parentOf(41, runner("darwin", "   13\n")), 13);
  await assert.rejects(parentOf(41, runner("darwin", "")), /process 41 has no parent/u);
  assert.deepEqual(ran, [
    "powershell.exe -NoProfile -NonInteractive -Command (Get-CimInstance Win32_Process -Filter \"ProcessId=41\").ParentProcessId",
    "ps -o ppid= -p 41",
    "ps -o ppid= -p 41",
  ]);
});

test("the process host starts detached processes and reads processes", async () => {
  const marker = path.join(await mkdtemp(path.join(tmpdir(), "netwasm-host-")), "started");
  try {
    processHost.start(process.execPath, ["-e", `require("node:fs").writeFileSync(${JSON.stringify(marker)}, "yes")`]);
    await until(async () => (await readFile(marker, "utf8").catch(() => "")) === "yes", "the detached process");
  } finally {
    await rm(path.dirname(marker), { recursive: true, force: true });
  }
  assert.equal(await processHost.run(process.execPath, ["-e", "process.stdout.write('5')"]), "5");
  await assert.rejects(processHost.run(path.join(tmpdir(), "netwasm-missing-command"), []), { code: "ENOENT" });
  assert.match(await processHost.readText(fileURLToPath(import.meta.url)), /^import assert/mu);
  assert.equal(processHost.alive(process.pid), true);
  const ended = spawn(process.execPath, ["-e", "0"]);
  await new Promise(resolve => ended.once("exit", resolve));
  assert.equal(processHost.alive(ended.pid), false);
  if (process.platform === "linux") assert.equal(await parentOf(process.pid, processHost), process.ppid);
});

test("rejects invalid arguments", async () => {
  await withSite(async site => {
    for (const arguments_ of [[], ["--site"], ["--port", "80"], ["--site", site, "--port", "x"],
      ["--site", site, "--port", "70000"], ["--site", site, "--site", site], ["--site", site, "--extra", "1"],
      ["--site", site, "--owner", "1"], ["--site", site, "--token", token], ["--server", "--site", site],
      ["--server", "--site", site, "--owner", "1"], ["--server", "--site", site, "--token", token],
      ["--server", "--site", site, "--owner"], ["--server", "--site", site, "--owner", "1", "--token"],
      ["--server", "--site", site, "--owner", "1", "--token", "abc"], ["--site", site, "--edits"], ["--site", site, "--edits", "a", "--edits", "b"],
      ["--site", site, "--edits", "a", "--editor", "b", "--compiler", "c"]]) {
      await assert.rejects(run(arguments_, () => {}),
        error => error instanceof DevServerError && /usage: netwasm-serve\.mjs --site/u.test(error.message),
        arguments_.join(" "));
    }
  });
});

test("runs as a command and its session ends with the process that ran it", async () => {
  await withSite(async site => {
    // The launcher's parent owns the session, as dotnet run does.
    const parent = spawn(process.execPath, ["-e", `require("node:child_process").spawn(process.execPath,
      [${JSON.stringify(command)}, "--site", ${JSON.stringify(site)}, "--port", "0"], { stdio: "inherit" });
      setInterval(() => {}, 1 << 30);`], { stdio: ["ignore", "pipe", "pipe"], detached: true });
    try {
      const line = await new Promise((resolve, reject) => {
        let output = "";
        parent.stdout.on("data", chunk => {
          output += chunk;
          if (output.includes("\n")) resolve(output.split("\n")[0]);
        });
        parent.once("exit", code => reject(new Error(`exited with ${code}`)));
      });
      const url = /^Now listening on: (http:\/\/localhost:\d+\/)$/u.exec(line)[1];
      assert.equal(await (await fetch(url.replace("localhost", "127.0.0.1"))).text(), `<!doctype html>${pageScript(await mapVersion(site))}<p>page</p>`);
    } finally {
      process.kill(-parent.pid, "SIGKILL");
    }
    await until(async () => (await state(site)) === null, "the session to end with its owner");

    // A deliberate failure prints its message; a defect, such as a site map that is not JSON, its whole stack.
    const failure = async arguments_ => {
      const failed = spawn(process.execPath, [command, ...arguments_], { stdio: ["ignore", "ignore", "pipe"] });
      let stderr = "";
      failed.stderr.on("data", chunk => { stderr += chunk; });
      const code = await new Promise(resolve => failed.once("exit", resolve));
      assert.equal(code, 1);
      return stderr;
    };
    const usage = await failure([]);
    assert.match(usage, /^netwasm-serve: usage:/u);
    assert.doesNotMatch(usage, /\n\s+at /u);
    const malformed = path.join(path.dirname(site), "malformed.json");
    await writeFile(malformed, "{");
    const defect = await failure(["--site", malformed]);
    assert.match(defect, /^netwasm-serve: SyntaxError: /u);
    assert.match(defect, /\n\s+at /u);
  });
});
