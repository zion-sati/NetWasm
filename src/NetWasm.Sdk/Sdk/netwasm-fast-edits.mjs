// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// While dotnet watch does not see the C# files of a project, the session's server watches them. It tells a process that keeps
// the C# compiler loaded of each saved file, and that process makes the edit or says that a build is needed. A build comes about
// as for any other file of the site: the launcher ends and leaves a request (netwasm-site-sources.mjs). Whatever goes wrong here
// ends in a build too.

import { spawn } from "node:child_process";
import { appendFile, lstat, mkdir, open, readFile, readdir, realpath, rm, stat, writeFile } from "node:fs/promises";
import { dirname, join, relative, resolve, sep } from "node:path";
import { createInterface } from "node:readline";

import { compilingPath, neededPath, requestBuild, wholePath, withdrawRequest } from "./netwasm-site-sources.mjs";

// What the server has to say, for the launcher, since only that one has a terminal.
const saidPath = site => `${site}.said`;
// How much of that a launcher has printed. The next one goes on there: the server also speaks while a build runs and there is none.
const printedPath = site => `${site}.said.printed`;
const note = "fast-edit.json";
// A build leaves a file of this kind when it starts, with a name of its own, in place of the one of the build before.
const markKind = ".build";
const usual = {
  // Between two looks at the files, but at least ten times what a look takes.
  look: 50,
  search: 1000,
  // An analyzer may take its time, and so may the first edit of a large project.
  answer: 120000,
};
// After as many without an edit that the page got in between, there are no more edits in the session.
const mostFailures = 2;
// A save during each of two builds is no reason to give up, but one that every build brings again is.
const mostBuildsBeforeReady = 5;

const none = () => "";
const readState = path => stat(path).then(({ mtimeMs, size }) => `${mtimeMs} ${size}`, none);
const nothing = () => {};
const isCSharp = path => /\.cs$/iu.test(path);
/** Names of files and lines of source code can hold what a terminal takes for a command, or turn the order of its text around. */
export const printable = text => text.replaceAll("\r\n", "\n").replace(/[^\P{Cc}\t\n]|\p{Bidi_Control}/gu, "\ufffd");

// The C# files that the last build compiled, but for generated ones.
export const readCSharpFiles = async site =>
  (await readFile(compilingPath(site), "utf8").catch(none)).split(/\r?\n/u).filter(isCSharp);

// dotnet watch and launch profiles give the program that they run variables with which .NET loads other code into it. So the
// process gets of .NET only those that the build had too, and what dotnet itself needs.
const environmentOf = (environment, ofBuild) => {
  const names = new Set(ofBuild.map(name => name.toUpperCase()));
  return Object.fromEntries(Object.entries(environment).filter(([name]) =>
    !/^(?:DOTNET|COMPlus|CORECLR|COR)_/iu.test(name) || /^DOTNET_(?:ROOT(?:_\w+)?|HOST_PATH|NOLOGO|CLI_TELEMETRY_OPTOUT)$/iu.test(name) || names.has(name.toUpperCase())));
};

/**
 * The process: `editor` has the paths of its program, of dotnet, of the C# compiler's configuration and of the edits' folder;
 * `variables` has the names of those that the build noted.
 */
export const startEditor = (editor, variables) => spawn(editor.dotnet, ["exec", "--runtimeconfig", editor.compiler, editor.program, editor.folder],
  { cwd: editor.directory, env: environmentOf(process.env, variables), stdio: ["pipe", "pipe", "ignore"] });

// All C# files that the project can take from the folders: the .NET SDK leaves out the project's own output, and each folder whose
// name starts with a dot, and it looks into linked folders. A link can lead back to where it is, so where a folder is counts and not
// how its path is written: nothing reaches the folders themselves again, and each place that a link leads to is searched once.
async function findCSharpFiles(folders, output) {
  const found = [];
  const placeOf = path => realpath(path).catch(nothing);
  const starts = await Promise.all(folders.map(placeOf));
  const done = new Set([...starts, ...await Promise.all(output.map(placeOf))]);
  const linked = new Set();
  const isFolder = async (entry, path, place) => {
    if (!entry.isSymbolicLink()) return entry.isDirectory();
    if (linked.has(place) || (await stat(path).catch(nothing))?.isDirectory() !== true) return false;
    linked.add(place);
    return true;
  };
  const search = async (folder, folderPlace) => {
    for (const entry of await readdir(folder, { withFileTypes: true }).catch(nothing) ?? []) {
      const path = join(folder, entry.name);
      if (isCSharp(path) && !entry.isDirectory()) {
        found.push(path);
        continue;
      }
      if (entry.name.startsWith(".")) continue;
      const place = entry.isSymbolicLink() ? await placeOf(path) : join(folderPlace, entry.name);
      if (!done.has(place) && await isFolder(entry, path, place)) await search(path, place);
    }
  };
  for (const [index, folder] of folders.entries()) await search(folder, starts[index]);
  return found;
}

// The folders that the build found, and the files in them that it did not compile although they were there. A build may write such a
// file again each time, as in the obj of a project below this one. So `asked` has those that no build compiled so far, with the marks
// that were there when each was found: a build with another mark began after that and has left the file out. Times would not tell, as
// those of files are not the clock's: they are some milliseconds behind it, and seconds on a drive of another computer.
async function readBuild(folder, directory, compiled, asked) {
  const { Identity: identity, Folders: folders, OwnFolder: own, Variables: { Names: variables } } = JSON.parse(await readFile(join(folder, note), "utf8"));
  if (typeof own !== "string") throw new Error("The last build has another version of NetWasm.");
  const mark = identity + markKind;
  const { mtimeMs: started } = await stat(join(folder, mark));
  const taken = new Set(compiled);
  const left = [];
  const obj = resolve(own);
  const output = [obj, join(directory, "bin"), join(directory, "obj")];
  for (const path of await findCSharpFiles(folders, output)) {
    // A file that came while the build ran may be missing in it.
    if (!taken.has(path) && (asked.get(path)?.has(mark) === false || await stat(path).then(({ ctimeMs }) => ctimeMs < started, nothing))) left.push(path);
  }
  return { folders, left, own: obj, output, variables };
}

// Makes a folder again, but only from the project's own obj down, and through no link that did not lead to the same place before.
async function restore(folder, place, own) {
  if (!(folder + sep).startsWith(own + sep)) return true;
  if (!await restore(dirname(folder), dirname(place), own)) return false;
  await mkdir(folder).catch(nothing);
  return await lstat(folder).then(found => found.isDirectory(), nothing) || await realpath(folder).catch(nothing) === place;
}

/** Watches the C# files until the function that it gives back is called. */
export function startFastEdits(site, editor, start = startEditor, times = usual) {
  let child = null;
  // Whether the process waits for a build, loads what one left, or takes edits; or whether there are no more of them.
  let phase = "waiting";
  let build = "";
  // The last one that was read to its end.
  let taken = "";
  let files = new Map();
  let folders = [];
  // The project's obj, and where the folder of the site was at the last build. Before the first one nobody knows them.
  let own = null;
  let output = [];
  let place = "";
  let variables = [];
  let known = new Set();
  let left = new Map();
  const gone = new Set();
  let failures = 0;
  // Why a build is needed that could not be asked for yet, as on a full disk.
  let wanted = null;
  let buildsBeforeReady = 0;
  let deadline = Infinity;
  // The saves that the page does not have yet: how many the process had been told of by then, which files, and when.
  let saves = [];
  let told = 0;
  // How many builds the process has been told of and not begun to load. What it says until then is about the build before.
  let unheard = 0;
  let isSaved = false;
  // Whether it was told of a file that the last build did not compile.
  let hasOther = false;
  let searched = 0;
  let isStopped = false;
  let work = Promise.resolve();
  const inTurn = action => (work = work.then(() => (isStopped ? undefined : action())).catch(fail));
  // Someone may delete obj while the session runs. Then no build comes by itself, as dotnet watch does not see the C# files.
  // A project that is gone stays gone.
  const makeFolder = () => stat(editor.directory).then(() => own !== null && restore(dirname(site), place, own)).catch(nothing);
  const say = line => makeFolder().then(() => appendFile(saidPath(site), line + "\n")).catch(nothing);

  const end = (isBroken = false) => {
    deadline = Infinity;
    // It ends with its input, if it still listens. Without this name its end is no surprise.
    // It has none if the system could not start it.
    child?.stdin?.end();
    if (isBroken) child?.kill("SIGKILL");
    child = null;
  };
  const tell = message => {
    deadline = Date.now() + times.answer;
    child.stdin.write(message + "\n");
  };
  const load = () => {
    phase = "loading";
    if (child === null) {
      const started = child = start(editor, variables);
      unheard = 0;
      const isGone = () => { if (child === started) return fail(new Error("The process of the C# compiler ended.")); };
      started.once("error", () => inTurn(isGone));
      started.once("exit", () => inTurn(isGone));
      // Said to a process that is gone; its end is noticed.
      started.stdin.on("error", nothing);
      createInterface({ input: started.stdout }).on("line", line => inTurn(() => { if (child === started) return hear(JSON.parse(line)); }));
    }
    told = 0;
    unheard++;
    // It looks at all files by itself first.
    for (const save of saves) save.number = 0;
    tell("load");
    // It takes from the build what belongs to the project.
    if (hasOther) {
      told++;
      tell("files");
    }
  };
  const askForBuild = async reason => {
    // A look that still ran at the end has met the next session, which begins with a build.
    if (isStopped) return;
    if (phase !== "off") phase = "waiting";
    wanted = reason;
    await makeFolder();
    // The launcher ends for the one, and dotnet watch builds for the other where no launcher runs. Without the note nobody knows: a build
    // runs or has failed, or beside dotnet watch someone built the project or cleaned it.
    await Promise.all([writeFile(neededPath(site), `${Date.now()} ${reason}`), build === "" ? requestBuild(site) : null]).then(() => { wanted = null; }, nothing);
  };
  const stopEdits = async reason => {
    end();
    phase = "off";
    await say(`NetWasm: ${reason} Each edit of a C# file is a build until dotnet watch starts again.`);
  };
  const fail = async error => {
    end(true);
    if (++failures === mostFailures) await stopEdits(`The fast edits failed twice: ${error.message}`);
    await askForBuild(`An edit failed: ${error.message}`);
  };

  // What the page got with an answer that came after so many saves. A later one may be on its way to the process.
  const describePlaced = heard => {
    const placed = saves.filter(({ number }) => number <= heard);
    saves = saves.filter(({ number }) => number > heard);
    const [first, ...others] = new Set(placed.flatMap(({ files }) => files));
    // The process finds by itself what was saved while a build ran, or while it answered.
    if (first === undefined) return "NetWasm: The page has the last edit.";
    const names = relative(editor.directory, first) + (others.length === 0 ? "" : others.length === 1 ? " and 1 other file" : ` and ${others.length} other files`);
    return `NetWasm: ${names} updated in ${((Date.now() - placed.at(-1).at) / 1000).toFixed(1)} s.`;
  };

  const hear = async ({ kind, needsBuild, lines, saves: heard }) => {
    if (kind === "Loading") unheard--;
    if (kind === "Loading" || unheard > 0) return;
    const text = lines.join("\n");
    const isEdit = kind === "Placed" || kind === "Edit";
    // A save that was told since still waits for its answer.
    deadline = (isEdit || kind === "Ready") && heard < told ? Date.now() + times.answer : Infinity;
    switch (kind) {
      case "Ready":
        phase = "ready";
        buildsBeforeReady = 0;
        return;
      case "Placed":
        failures = 0;
        await say([...lines, describePlaced(heard)].join("\n"));
        return;
      case "Edit":
        if (text !== "") await say(text);
        return;
      case "Restart":
        end();
        load();
        return;
      case "Build":
        // Another build runs already, and the process has noticed what that one writes. The next session looks at all files of it, and
        // the page has every save. Where that build fails or was a clean, the next save asks for one.
        if (build === "" && saves.length === 0) return;
        // A build that changes nothing about the reason would be followed by another one without end.
        if (phase === "loading" && ++buildsBeforeReady === mostBuildsBeforeReady) await stopEdits(text);
        break;
      case "Off":
        await stopEdits(text);
        break;
      default:
        throw new Error(text);
    }
    // A save may have crossed this answer. The process knows nothing of it, and nobody is left who reads it.
    if (needsBuild || isSaved) await askForBuild(text);
  };

  const buildEnded = async () => {
    // It has what was saved by then, or the process and the launcher find out that it does not.
    await withdrawRequest(site);
    const compiled = await readCSharpFiles(site);
    files = new Map(await Promise.all(compiled.map(async path => [path, await readState(path)])));
    const found = await readBuild(editor.folder, editor.directory, compiled, left);
    ({ folders, own, output, variables } = found);
    taken = build;
    place = await realpath(dirname(site));
    left = new Map(found.left.map(path => [path, new Set()]));
    known = new Set([...compiled, ...found.left]);
    saves = [];
    isSaved = false;
    hasOther = false;
    wanted = null;
    if (phase !== "off") load();
  };
  // The files that were saved or deleted since the last look, and the first one that is new.
  const findSaved = async () => {
    const saved = [];
    await Promise.all([...files].map(async ([path, before]) => {
      const now = await readState(path);
      if (now === before) return;
      files.set(path, now);
      saved.push(path);
    }));
    if (Date.now() - searched < times.search) return { saved, added: [] };
    const from = Date.now();
    const there = new Set(await findCSharpFiles(folders, output));
    // One that is gone before its build began may come back while that runs. It is new again then, but only once: a build may delete
    // and write such a file each time.
    for (const path of [...left.keys()].filter(path => !there.has(path) && !gone.has(path))) {
      gone.add(path);
      left.delete(path);
      known.delete(path);
    }
    const added = [...there].filter(path => !known.has(path));
    // Whether the project has it or not: its next save is an edit like any other.
    await Promise.all(added.map(async path => {
      known.add(path);
      files.set(path, await readState(path));
    }));
    searched = Date.now() + 10 * (Date.now() - from);
    return { saved, added };
  };
  const look = async () => {
    // Someone needs the module whole after each edit, which only a build makes. The launcher asks for the first one and says so.
    if (phase !== "off" && await readState(wholePath(site)) !== "") {
      end();
      phase = "off";
    }
    const now = await readState(join(editor.folder, note));
    if (now !== build) {
      build = now;
      if (now !== "") await buildEnded().catch(async error => { if (await readState(join(editor.folder, note)) === now) throw error; });
      else if (phase !== "off") phase = "waiting";
    }
    if (wanted !== null) await askForBuild(wanted);
    const { saved, added } = await findSaved();
    const path = added[0] ?? saved[0];
    // Where a build is asked for already, it finds this file too.
    if (path !== undefined && (build === "" || phase !== "waiting")) {
      // A build can leave out a new one, also a build that the process asks for.
      if (added.length > 0) {
        const marks = new Set((await readdir(editor.folder).catch(nothing) ?? []).filter(name => name.endsWith(markKind)));
        for (const file of added) left.set(file, marks);
      }
      if (phase === "loading" || phase === "ready") {
        saves.push({ number: ++told, files: [...added, ...saved], at: Date.now() });
        isSaved = true;
        hasOther ||= added.length > 0;
        tell(added.length === 0 ? "changed" : "files");
      }
      else await askForBuild(`${relative(editor.directory, path)} ${added.length === 0 ? "changed" : "is new"}.`);
    }
    if (Date.now() > deadline) throw new Error("The process of the C# compiler does not answer.");
  };

  let timer;
  const lookAgain = async () => {
    const from = Date.now();
    await inTurn(look);
    if (!isStopped) timer = setTimeout(lookAgain, Math.max(times.look, 10 * (Date.now() - from)));
  };
  const forgetSaid = () => Promise.all([saidPath(site), printedPath(site)].map(path => rm(path, { force: true }).catch(nothing)));
  void forgetSaid().then(lookAgain);
  return async () => {
    isStopped = true;
    // A look that still runs may find the note of the next session.
    const last = taken;
    clearTimeout(timer);
    await work;
    end();
    await forgetSaid();
    // The next session begins with a build. Until then nobody needs what this one left.
    const path = join(editor.folder, note);
    if (await readState(path) === last) await rm(path, { force: true });
  };
}

/** Prints what the server says and no launcher has printed, until the function that it gives back is called. */
export async function followServer(site, log, pause = 100) {
  let position = Number(await readFile(printedPath(site), "utf8").catch(none)) || 0;
  const read = async () => {
    const { size } = await stat(saidPath(site)).catch(() => ({ size: 0 }));
    // A new session begins a new file.
    if (size < position) position = 0;
    if (size === position) return;
    const file = await open(saidPath(site), "r");
    try {
      const { buffer, bytesRead } = await file.read(Buffer.alloc(size - position), 0, size - position, position);
      const end = buffer.subarray(0, bytesRead).lastIndexOf(10) + 1;
      if (end === 0) return;
      position += end;
      log(printable(buffer.toString("utf8", 0, end - 1)));
      await writeFile(printedPath(site), `${position}`);
    } finally {
      await file.close();
    }
  };
  let reading = Promise.resolve();
  const timer = setInterval(() => { reading = reading.then(read).catch(nothing); }, pause).unref();
  return async () => {
    clearInterval(timer);
    await reading;
    await read().catch(nothing);
  };
}
