// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// dotnet run and dotnet watch on a browser project: a development server that serves the
// project's site on the loopback interface for the whole session, as an npm dev server does.
// The site is the map the build writes: every file publish would copy, at the path it is served
// at, served from where it is. The run command is a launcher. The first one starts the server,
// detached from itself, so dotnet watch, which restarts the run command after every rebuild,
// never stops it; later ones join the session. The server exits when every process that joined
// it has exited. It tells the pages it served about each build that changes the site. In a site
// with hot reload the build put netwasm.hot-reload.mjs into the pages, which then take the edit or
// load again; the server puts a script of its own into the pages of any other site, which loads
// them again (netwasm-reload.js). A development server only: files are read on every request and
// never cached.

import { execFile, spawn } from "node:child_process";
import { randomBytes } from "node:crypto";
import { unwatchFile, watchFile } from "node:fs";
import { open, readFile, rename, rm, stat, writeFile } from "node:fs/promises";
import { createServer } from "node:http";
import { extname, posix, relative, resolve } from "node:path";
import { pipeline } from "node:stream/promises";
import { setTimeout as pause } from "node:timers/promises";
import { fileURLToPath } from "node:url";

import { followServer, printable, readCSharpFiles, startFastEdits } from "./netwasm-fast-edits.mjs";
import { haveChanged, readContents } from "./netwasm-site-changes.mjs";
import { forgetWholeModules, mayAskForBuild, needsWholeModule, waitForWholeModule } from "./netwasm-site-modules.mjs";
import { changedSource, neededPath, repeatRequests, requestBuild, wholePath } from "./netwasm-site-sources.mjs";

const defaultPort = 5080;
const command = fileURLToPath(new URL("./netwasm-serve.mjs", import.meta.url));
const pageScript = new URL("./netwasm-reload.js", import.meta.url);
// What a build with hot reload adds to its site: the page's side and the record of the newest build, which is written after
// every other file. The page's side listens for builds at an address beside them.
const hotReloadModule = "netwasm.hot-reload.mjs";
const hotReloadRecord = "netwasm.hot-reload.json";
const hotReloadEvents = "netwasm.hot-reload.events";
const types = new Map(Object.entries({
  ".css": "text/css; charset=utf-8",
  ".gif": "image/gif",
  ".html": "text/html; charset=utf-8",
  ".ico": "image/x-icon",
  ".jpeg": "image/jpeg",
  ".jpg": "image/jpeg",
  ".js": "text/javascript; charset=utf-8",
  ".json": "application/json",
  ".map": "application/json",
  ".mjs": "text/javascript; charset=utf-8",
  ".png": "image/png",
  ".svg": "image/svg+xml",
  ".txt": "text/plain; charset=utf-8",
  ".wasm": "application/wasm",
  ".webp": "image/webp",
  ".woff2": "font/woff2",
}));

// A failure the person running the project can act on (its usage, a site that is not built, a page that is not
// published, a server that cannot listen or answer): its message says all. Any other error is a defect, which the
// command prints whole.
export class DevServerError extends Error {
  constructor(message) {
    super(message);
    this.name = "DevServerError";
  }
}

// Where a session over a site keeps its state: beside the site's map.
export const sessionStatePath = site => resolve(site) + ".server.json";

// The site's map: each path, and the file served there.
export async function readSite(path) {
  const value = JSON.parse(await readFile(path, "utf8"));
  const files = value?.files;
  if (typeof files !== "object" || files === null || Array.isArray(files)
      || Object.values(files).some(file => typeof file !== "string")) {
    throw new Error(`${path} is not a site map`);
  }
  return new Map(Object.entries(files));
}

// The path of a site's file with a name that only one file of a site has.
const pathOf = (files, name) => [...files.keys()].find(path => posix.basename(path) === name);

// A session: its token, the processes that joined it, the pages listening for changes, those of a
// site with hot reload, which listen for builds, the site's version, which the last change
// gave it, and whether dotnet watch builds the site while it is served.
export function createSession(token, version = 0, builds = false) {
  return { token, version, owners: new Set(), pages: new Set(), hotPages: new Set(), builds };
}

const reloadEvent = "event: reload\ndata: \n\n";

export function reloadPages(session) {
  for (const page of session.pages) page.write(reloadEvent);
}

export function announceBuild(session) {
  for (const page of session.hotPages) page.write("data:\n\n");
}

// Keeps a request's answer open for events, one of `listeners` until the page leaves.
function openEvents(request, response, listeners) {
  response.writeHead(200, { "cache-control": "no-store", "content-type": "text/event-stream" });
  response.write(": connected\n\n");
  listeners.add(response);
  request.once("close", () => listeners.delete(response));
}

// Serves the files a site's map names; `site.files` is the map, which the session replaces when
// the build writes it again. A path that names a folder serves the folder's index.html.
export function createSiteServer(site, session = null) {
  return createServer(async (request, response) => {
    if (session !== null && request.url.startsWith("/_netwasm/")) {
      await answerSession(request, response, session, site);
      return;
    }
    if (request.method !== "GET" && request.method !== "HEAD") {
      response.writeHead(405, { allow: "GET, HEAD" }).end();
      return;
    }
    let path;
    try {
      path = decodeURIComponent(new URL(request.url, "http://localhost").pathname).slice(1);
    } catch {
      response.writeHead(400).end();
      return;
    }
    if (session !== null && posix.basename(path) === hotReloadEvents && request.method === "GET") {
      openEvents(request, response, session.hotPages);
      return;
    }
    if (session !== null && await needsWholeModule(site.files, path, new URL(request.url, "http://localhost").searchParams)
        && !(session.builds && mayAskForBuild(request.headers) && await waitForWholeModule(site, path, { ended: () => response.destroyed }))) {
      response.writeHead(503, { "content-type": "text/plain; charset=utf-8" })
        .end(`${path} lacks the edits since it was last built whole. Build the project, with dotnet build or dotnet run.\n`);
      return;
    }
    const file = site.files.get(path === "" || path.endsWith("/") ? path + "index.html" : path);
    if (file === undefined) {
      // A page in a folder resolves its relative URLs against the folder.
      if (path !== "" && !path.endsWith("/") && [...site.files.keys()].some(key => key.startsWith(path + "/"))) {
        response.writeHead(301, { location: "/" + path + "/" }).end();
        return;
      }
      notFound(response);
      return;
    }
    try {
      const info = await stat(file);
      if (!info.isFile()) throw new Error("not a file");
      const type = types.get(extname(file).toLowerCase()) ?? "application/octet-stream";
      if (session !== null && type.startsWith("text/html") && pathOf(site.files, hotReloadModule) === undefined) {
        const page = withPageScript(await readFile(file, "utf8"), session);
        response.writeHead(200, { "cache-control": "no-store", "content-length": Buffer.byteLength(page), "content-type": type });
        response.end(request.method === "HEAD" ? undefined : page);
        return;
      }
      const content = request.method === "HEAD" ? null : await open(file);
      response.writeHead(200, { "cache-control": "no-store", "content-length": info.size, "content-type": type });
      if (content === null) response.end();
      // A file that stops reading, or a page that leaves, ends this answer only. The pipeline closes both ends, but not
      // the file of a page that left before it.
      else await pipeline(content.createReadStream(), response).finally(() => content.close()).catch(() => {});
    } catch {
      notFound(response);
    }
  });
}

// First in the page, so that it also loads a page again whose own scripts have an error.
function withPageScript(page, session) {
  const script = `<script src="/_netwasm/reload.js?version=${session.version}"></script>`;
  const start = /<head(?:\s[^>]*)?>/iu.exec(page) ?? /<!doctype[^>]*>/iu.exec(page);
  const at = start === null ? 0 : start.index + start[0].length;
  return page.slice(0, at) + script + page.slice(at);
}

// The session's own requests: who it is, a process joining it, the page's script, and the changes
// it listens for.
async function answerSession(request, response, session, site) {
  const { pathname, searchParams } = new URL(request.url, "http://localhost");
  const route = `${request.method} ${pathname}`;
  if (route === "GET /_netwasm/session") {
    response.writeHead(200, { "cache-control": "no-store", "content-type": "application/json" })
      .end(JSON.stringify({ token: session.token, site: site.path }));
  } else if (route === "POST /_netwasm/owners") {
    let body = "";
    for await (const chunk of request) body += chunk;
    if (!/^\d{1,10}$/u.test(body) || Number(body) === 0) {
      response.writeHead(400).end();
      return;
    }
    session.owners.add(Number(body));
    response.writeHead(204).end();
  } else if (route === "GET /_netwasm/events") {
    openEvents(request, response, session.pages);
    // The site changed since the page was served.
    const served = searchParams.get("version");
    if (served !== null && served !== String(session.version)) response.write(reloadEvent);
  } else if (route === "GET /_netwasm/reload.js") {
    response.writeHead(200, { "cache-control": "no-store", "content-type": types.get(".js") }).end(await readFile(pageScript));
  } else {
    notFound(response);
  }
}

function notFound(response) {
  response.writeHead(404, { "content-type": "text/plain; charset=utf-8" }).end("Not found\n");
}

// The processes the launcher runs: the server, detached from it, and the commands that name a
// process's parent.
export const processHost = {
  environment: process.env,
  directory: process.cwd(),
  parent: process.ppid,
  platform: process.platform,
  start: (file, arguments_) => spawn(file, arguments_, { detached: true, stdio: "ignore" }).unref(),
  run: (file, arguments_) => new Promise((resolveOutput, reject) =>
    execFile(file, arguments_, (error, output) => (error ? reject(error) : resolveOutput(output)))),
  readText: path => readFile(path, "utf8"),
  // How long a launcher waits for the server it started to listen.
  startup: 15000,
  // How often a launcher looks whether the server still runs.
  look: 1000,
  // A process exists while it can be signaled, or refuses to be.
  alive: pid => {
    try {
      process.kill(pid, 0);
      return true;
    } catch (error) {
      return error.code === "EPERM";
    }
  },
};

// Usage: netwasm-serve.mjs --site <file> [--port <port>]. --site names the map the build wrote.
// Without --port the server takes 5080, or a free port when 5080 is in use. The launcher returns
// true: it waits until it is stopped, or, under dotnet watch, ends once a file of the site changes
// that dotnet watch does not build for by itself. Its --detach and --server forms are the session's own. The build adds what the
// edits of its C# files need (netwasm-fast-edits.mjs): --edits <folder> --editor <program> --compiler <configuration> --dotnet <path>.
export async function run(arguments_, log, host = processHost) {
  const options = readArguments(arguments_);
  if (options.mode === "detach") {
    host.start(process.execPath, [command, "--server", ...arguments_.slice(1)]);
    return false;
  }
  if (options.mode === "server") {
    await serveSession(options, host);
    return false;
  }
  const owner = await sessionOwner(host);
  const state = await launch(options, host, owner);
  log(`Now listening on: http://localhost:${state.port}/`);
  log(`Serving ${options.site}. Press Ctrl+C to stop.`);
  if (host.environment.DOTNET_WATCH !== "1") return true;
  const stopFollowing = await followServer(options.site, log);
  // A session that began without the edits does not watch the C# files, and dotnet watch does not see them now.
  const stopped = new AbortController();
  const unseen = typeof options.edits === "string" && state.edits !== true ? await readCSharpFiles(options.site) : [];
  const changed = await Promise.race([
    changedSource(options.site, unseen, stopped.signal),
    keepServer(state.pid, owner, options, log, host, stopped.signal),
  ]).finally(() => stopped.abort());
  if (changed === null) return true;
  await stopFollowing();
  log(printable(await reasonFor(changed, options.site, host.directory)));
  await requestBuild(options.site);
  return false;
}

async function reasonFor(changed, site, directory) {
  // Another process may have removed the file, or be writing it.
  const text = () => readFile(changed, "utf8").catch(() => "");
  if (changed === wholePath(site)) return `NetWasm: ${await text() || "A program"} was requested as a whole module. Building it with all edits, now and after each edit.`;
  if (changed === neededPath(site)) return `NetWasm: ${(await text()).replace(/^\d+ /u, "")} Building the site.`;
  return `NetWasm: ${relative(directory, changed)} changed. Building the site again.`;
}

// The user or the system may end the server alone. Then nobody would serve the page, or see the C# files, which dotnet watch
// leaves to it. So the launcher starts it again while the session has its owner. A C# file saved in between is one that nobody saw,
// so that needs a build. Otherwise it ends only with the signal, or if it cannot.
async function keepServer(pid, owner, options, log, host, signal) {
  for (;;) {
    await pause(host.look, undefined, { signal });
    if (host.alive(pid) || !host.alive(owner)) continue;
    const state = await launch(options, host, owner);
    pid = state.pid;
    log(`NetWasm: The development server had ended. It runs again on http://localhost:${state.port}/`);
    if (typeof options.edits !== "string") continue;
    await writeFile(neededPath(options.site), `${Date.now()} Nobody saw the C# files for a moment.`);
    return neededPath(options.site);
  }
}

// The launcher: joins the session over the site, or starts one.
export async function launch(options, host, owner) {
  const files = await readSite(options.site).catch(error => {
    if (error.code === "ENOENT") {
      throw new DevServerError(`${options.site} is missing: dotnet run serves the site the project's build maps, so build the project`);
    }
    throw error;
  });
  if (!files.has("index.html")) {
    throw new DevServerError("NWSDK052: dotnet run serves the page this project publishes, but it publishes no index.html. Add the "
      + "page, such as <Content Include=\"index.html\" CopyToPublishDirectory=\"PreserveNewest\" />, or run the project "
      + "whose page uses this one.");
  }
  const state = await liveSession(options.site) ?? await startSession(options, owner, host);
  const joined = await fetch(`http://127.0.0.1:${state.port}/_netwasm/owners`, { method: "POST", body: String(owner) });
  if (!joined.ok) throw new DevServerError(`the development server on port ${state.port} refused to join the session`);
  return state;
}

// The process whose session this is: dotnet run, which starts the launcher, or dotnet watch,
// which starts dotnet run again after every rebuild.
export async function sessionOwner(host) {
  if (host.environment.DOTNET_WATCH !== "1") return host.parent;
  try {
    return await parentOf(host.parent, host);
  } catch {
    return host.parent;
  }
}

export async function parentOf(pid, host) {
  let parent;
  if (host.platform === "linux") {
    // pid (comm) state ppid ...: the command name may hold spaces and parentheses.
    const status = await host.readText(`/proc/${pid}/stat`);
    parent = status.slice(status.lastIndexOf(")") + 2).split(" ")[1];
  } else if (host.platform === "win32") {
    parent = await host.run("powershell.exe", ["-NoProfile", "-NonInteractive", "-Command",
      `(Get-CimInstance Win32_Process -Filter "ProcessId=${pid}").ParentProcessId`]);
  } else {
    parent = await host.run("ps", ["-o", "ppid=", "-p", String(pid)]);
  }
  const value = Number(String(parent).trim());
  if (!Number.isSafeInteger(value) || value <= 0) throw new Error(`process ${pid} has no parent`);
  return value;
}

// The session the state beside the site names, when its server answers for this site.
export async function liveSession(site) {
  try {
    const state = JSON.parse(await readFile(sessionStatePath(site), "utf8"));
    const answer = await fetch(`http://127.0.0.1:${state.port}/_netwasm/session`, { signal: AbortSignal.timeout(2000) });
    const session = await answer.json();
    return session.token === state.token && session.site === resolve(site) ? state : null;
  } catch {
    return null;
  }
}

async function startSession(options, owner, host) {
  const token = randomBytes(16).toString("hex");
  await rm(sessionStatePath(options.site), { force: true });
  host.start(process.execPath, [command, "--detach", "--site", options.site, "--owner", String(owner), "--token", token,
    ...(options.port === null ? [] : ["--port", String(options.port)]),
    ...(typeof options.edits !== "string" ? [] : ["--edits", options.edits, "--editor", options.editor, "--compiler", options.compiler, "--dotnet", options.dotnet])]);
  for (const deadline = Date.now() + host.startup; Date.now() < deadline;) {
    const state = await readFile(sessionStatePath(options.site), "utf8").then(JSON.parse, () => null);
    if (state?.token === token) {
      if (typeof state.error === "string") throw new DevServerError(state.error);
      return state;
    }
    await new Promise(resolveDelay => setTimeout(resolveDelay, 20));
  }
  throw new DevServerError("the development server did not start");
}

// The server: serves the site until every process that joined the session has exited, and tells
// its pages of each build that changes the site. It returns the session and how to stop it.
export async function serveSession(options, host) {
  const path = resolve(options.site);
  const session = createSession(options.token, versionOf(await stat(path)), host.environment.DOTNET_WATCH === "1");
  await forgetWholeModules(path);
  session.owners.add(options.owner);
  const site = { path, files: await readSite(path) };
  let contents = await readContents(site.files);
  const server = createSiteServer(site, session);
  let port;
  try {
    port = await listen(server, options.port ?? defaultPort).catch(error => {
      if (options.port === null && error.code === "EADDRINUSE") return listen(server, 0);
      throw error;
    });
  } catch (error) {
    await writeState(options.site, { token: options.token, error: `the development server cannot listen: ${error.message}` });
    throw error;
  }
  const watched = new Map();
  const follow = (file, changed) => {
    const listener = (current, previous) => {
      if (current.mtimeMs !== 0 && current.mtimeMs !== previous.mtimeMs) changed(current);
    };
    watched.set(file, listener);
    watchFile(file, { interval: 100 }, listener);
  };
  // A map that does not read yet is being written; the next change reads it.
  let reading = Promise.resolve();
  const readAgain = then => {
    reading = reading.then(async () => {
      site.files = await readSite(site.path);
      followRecord();
      await then();
    }).catch(() => {});
  };
  // The pages of a site with hot reload look at the record, so it is the record that tells them of a build.
  const followRecord = () => {
    const record = site.files.get(pathOf(site.files, hotReloadRecord));
    if (record !== undefined && !watched.has(record)) follow(record, () => readAgain(() => announceBuild(session)));
  };
  follow(site.path, current => readAgain(async () => {
    const before = contents;
    contents = await readContents(site.files, before);
    if (!haveChanged(before, contents)) return;
    session.version = versionOf(current);
    reloadPages(session);
  }));
  followRecord();
  const stopRequests = repeatRequests(site.path);
  const makesEdits = session.builds && typeof options.edits === "string";
  const stopEdits = makesEdits
    ? startFastEdits(site.path, { directory: host.directory, folder: options.edits, program: options.editor, compiler: options.compiler, dotnet: options.dotnet }, host.edit)
    : () => {};
  let stopped;
  const done = new Promise(resolveStopped => { stopped = resolveStopped; });
  const monitor = setInterval(() => {
    for (const owner of session.owners) {
      if (!host.alive(owner)) session.owners.delete(owner);
    }
    if (session.owners.size === 0) void stop();
  }, 250);
  const stop = async () => {
    clearInterval(monitor);
    for (const [file, listener] of watched) unwatchFile(file, listener);
    stopRequests();
    await stopEdits();
    server.closeAllConnections();
    await new Promise(resolveClosed => server.close(resolveClosed));
    const state = await readFile(sessionStatePath(options.site), "utf8").then(JSON.parse, () => null);
    if (state?.token === options.token) await rm(sessionStatePath(options.site), { force: true });
    await forgetWholeModules(path);
    stopped();
  };
  await writeState(options.site, { token: options.token, port, pid: process.pid, loadPatches: session.builds, edits: makesEdits, owner: options.owner });
  return { session, server, port, stop, done };
}

// When the build wrote the map, which a server that starts again over the same site also reads.
const versionOf = map => Math.trunc(map.mtimeMs);

async function writeState(site, state) {
  const path = sessionStatePath(site);
  await writeFile(path + ".tmp", JSON.stringify(state));
  await rename(path + ".tmp", path);
}

const usage = "usage: netwasm-serve.mjs --site <file> [--port <port>]";

function readArguments(values) {
  const options = { mode: "launch", site: null, port: null, owner: null, token: null, edits: null, editor: null, compiler: null, dotnet: null };
  let index = 0;
  if (values[0] === "--detach" || values[0] === "--server") {
    options.mode = values[0].slice(2);
    index = 1;
  }
  const own = options.mode !== "launch";
  for (; index < values.length; index += 2) {
    const [name, value] = [values[index], values[index + 1]];
    if (name === "--site" && value !== undefined && options.site === null) options.site = resolve(value);
    else if (name === "--port" && /^\d{1,5}$/u.test(value ?? "") && Number(value) <= 65535 && options.port === null) options.port = Number(value);
    else if (name === "--owner" && /^\d{1,10}$/u.test(value ?? "") && options.owner === null && own) options.owner = Number(value);
    else if (name === "--token" && /^[0-9a-f]{32}$/u.test(value ?? "") && options.token === null && own) options.token = value;
    else if (/^--(?:edits|editor|compiler|dotnet)$/u.test(name) && value !== undefined && options[name.slice(2)] === null) options[name.slice(2)] = resolve(value);
    else throw new DevServerError(usage);
  }
  const editing = [options.edits, options.editor, options.compiler, options.dotnet].filter(value => value !== null).length;
  if (editing !== 0 && editing !== 4) throw new DevServerError(usage);
  if (options.site === null || (own && (options.owner === null || options.token === null))) throw new DevServerError(usage);
  return options;
}

function listen(server, port) {
  return new Promise((resolvePort, reject) => {
    const failed = error => reject(error);
    server.once("error", failed);
    server.listen(port, "127.0.0.1", () => {
      server.off("error", failed);
      resolvePort(server.address().port);
    });
  });
}
