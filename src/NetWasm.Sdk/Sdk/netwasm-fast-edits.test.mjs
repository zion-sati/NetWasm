// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

import assert from "node:assert/strict";
import { execFileSync, spawn } from "node:child_process";
import { EventEmitter } from "node:events";
import { appendFile, mkdir, mkdtemp, open, readFile, readdir, rename, rm, rmdir, stat, symlink, unlink, utimes, writeFile } from "node:fs/promises";
import { tmpdir } from "node:os";
import path from "node:path";
import { PassThrough } from "node:stream";
import test from "node:test";

import { followServer, startEditor, startFastEdits } from "./netwasm-fast-edits.mjs";

const times = { look: 5, search: 5, answer: 5000 };
const delay = milliseconds => new Promise(resolve => setTimeout(resolve, milliseconds));
const read = file => readFile(file, "utf8").catch(() => "");
const isThere = file => stat(file).then(() => true, () => false);

async function until(condition, what, timeout = 5000) {
  for (const deadline = Date.now() + timeout; ;) {
    const value = await condition();
    if (value) return value;
    if (Date.now() > deadline) throw new Error(`timed out waiting for ${what}`);
    await delay(5);
  }
}

// The process of the C# compiler, as the server sees it.
class Editor extends EventEmitter {
  stdin = new PassThrough();
  stdout = new PassThrough();
  heard = "";
  killed = [];
  // Whether it leaves the build before as soon as it hears of the next one.
  isPrompt = true;
  constructor() {
    super();
    this.stdin.on("data", data => {
      this.heard += data;
      for (let loads = String(data).split("load\n").length - 1; this.isPrompt && loads > 0; loads--) this.answer("Loading");
    });
  }
  kill(signal) { this.killed.push(signal); }
  // It has heard of all saves since the last build, if nothing else is said.
  answer(kind, needsBuild = false, lines = [], saves = this.heard.split("load\n").at(-1).split("\n").length - 1) {
    this.stdout.write(JSON.stringify({ kind, needsBuild, lines, saves }) + "\n");
  }
  // Waits for all that it heard so far.
  hears(messages) { return until(() => this.heard === messages.map(message => message + "\n").join(""), `${messages}, not ${JSON.stringify(this.heard)}`); }
}

// A project with two C# files, and what its builds leave.
class Project {
  editors = [];
  builds = 0;
  constructor(root) {
    this.root = root;
    this.site = path.join(root, "obj", "site.json");
    this.edits = path.join(root, "obj", "fast-edit");
    this.note = path.join(this.edits, "fast-edit.json");
  }
  at(name) { return path.join(this.root, "app", name); }
  // In one step, since the server may look between a file's end and its new text, and tell of both.
  async save(name, text) {
    await writeFile(`${this.at(name)}.new`, text);
    await rename(`${this.at(name)}.new`, this.at(name));
  }
  async build({ folders = [path.join(this.root, "app")], compiled = ["a.cs", "sub/b.cs"], own = path.join(this.root, "obj") + path.sep, during = () => {}, mark = true, behind = 0 } = {}) {
    const identity = `build${++this.builds}`;
    if (mark) {
      const file = path.join(this.edits, `${identity}.build`);
      await writeFile(file, "");
      // As on a drive whose clock is that many seconds behind.
      if (behind > 0) await utimes(file, Date.now() / 1000 - behind, Date.now() / 1000 - behind);
    }
    await delay(15);
    await during();
    await writeFile(`${this.site}.compiling`, compiled.map(name => this.at(name)).concat(this.at("App.csproj")).join("\n"));
    // In one step, as the build does it.
    await writeFile(`${this.note}.new`, JSON.stringify({ Identity: identity, Folders: folders, OwnFolder: own, Variables: { Names: [`OF_${identity}`] } }));
    await rename(`${this.note}.new`, this.note);
  }
  start(more = {}, begin = (_, variables) => {
    const editor = Object.assign(new Editor(), { variables });
    this.editors.push(editor);
    return editor;
  }) {
    this.stop = startFastEdits(this.site, { directory: path.join(this.root, "app"), folder: this.edits }, begin, this.times = { ...times, ...more });
  }
  editor(index = 0) { return until(() => this.editors[index], `process ${index}`); }
  needed() { return read(`${this.site}.needed`); }
  asks(reason) { return until(async () => (await this.needed()).endsWith(reason), `a build because ${reason}`); }
  // Whether the process has heard of a new file since the last build, once. No build is needed for it.
  async tellsOnlyIf(isNew) {
    const last = () => this.editors[0].heard.split("load\n").at(-1).split("\n").filter(message => message === "files").length;
    if (isNew) await until(() => last() > 0, "a new file");
    await delay(80);
    assert.equal(last(), isNew ? 1 : 0);
  }
  // Until the server knows what the build compiled: it has the process load the project then.
  async buildAndLoad(build) {
    await this.build(build);
    await until(() => this.editors[0]?.heard.split("load\n").length === this.builds + 1, `load ${this.builds}`);
  }
  said() { return read(`${this.site}.said`); }
  // The first build, and the process that takes edits after it.
  async ready() {
    await this.build();
    const editor = await this.editor();
    await editor.hears(["load"]);
    editor.answer("Ready");
    await delay(20);
    return editor;
  }
}

async function withProject(action, more) {
  const project = new Project(await mkdtemp(path.join(tmpdir(), "netwasm-fast-edits-")));
  try {
    await mkdir(project.edits, { recursive: true });
    await mkdir(project.at("sub"), { recursive: true });
    for (const name of ["a.cs", "sub/b.cs", "left.cs"]) await project.save(name, "one");
    await delay(15);
    project.start(more);
    await action(project);
  } finally {
    await project.stop();
    await rm(project.root, { recursive: true, force: true });
  }
}

// Stands in for what the build compiled, and the server waits for the end of what is written to it. Whoever opens a pipe that nobody else
// has open waits forever, so it is open here for as long as the server can find it.
async function makePipe(project) {
  const name = `${project.site}.compiling`;
  execFileSync("mkfifo", [`${name}.new`]);
  const pipe = await open(`${name}.new`, "r+");
  await rename(`${name}.new`, name);
  return [name, pipe];
}

test("a saved file is an edit, and the user sees what the process says", () => withProject(async project => {
  const editor = await project.ready();
  await project.save("sub/b.cs", "two");
  await editor.hears(["load", "changed"]);
  // Saved again as it was.
  editor.answer("Edit");
  editor.answer("Edit", false, ["a.cs(1,1): error CS0103: no", "a second line"]);
  await until(async () => await project.said() === "a.cs(1,1): error CS0103: no\na second line\n", "the lines");

  // An editor may save by renaming.
  await writeFile(project.at("a.new"), "two");
  await rename(project.at("a.new"), project.at("a.cs"));
  await editor.hears(["load", "changed", "changed"]);
  // The process finds that it is gone.
  await rm(project.at("a.cs"));
  await editor.hears(["load", "changed", "changed", "changed"]);
  assert.equal(await project.needed(), "");
  assert.equal(project.editors.length, 1);
}));

test("a save that crosses the last answer needs a build", () => withProject(async project => {
  const first = await project.ready();
  await project.save("a.cs", "three");
  await first.hears(["load", "changed"]);
  // The new process finds the file itself.
  first.answer("Restart");
  const second = await project.editor(1);
  await second.hears(["load"]);
  assert.equal(await project.needed(), "");
  // It did not know of a save when it gave up.
  second.answer("Off", false, ["It cannot be loaded."]);
  await project.asks("It cannot be loaded.");
}));

test("without a save since the last build the end of the edits needs none", () => withProject(async project => {
  const editor = await project.ready();
  await project.save("a.cs", "two");
  await editor.hears(["load", "changed"]);
  await project.build();
  await editor.hears(["load", "changed", "load"]);
  editor.answer("Off", false, ["It cannot be loaded."]);
  await until(async () => (await project.said()).startsWith("NetWasm: It cannot be loaded."), "the reason");
  await delay(30);
  assert.equal(await project.needed(), "");
  // From now on each save is a build.
  await project.save("a.cs", "three");
  await project.asks("a.cs changed.");
}));

test("a save after an answer that asked for a build is in that build or asks for another", () => withProject(async project => {
  const editor = await project.ready();
  await project.save("a.cs", "three");
  await editor.hears(["load", "changed"]);
  editor.answer("Build", true, ["A definition changed."]);
  await project.asks("A definition changed.");
  await project.save("a.cs", "four");
  await project.build();
  await editor.hears(["load", "changed", "load"]);
  // The process compares the text with what the build read.
  editor.answer("Ready");
  editor.answer("Placed");
  await until(async () => /The page has the last edit\.\n$/u.test(await project.said()), "the edit");
}));

// Both may be on their way at once.
test("what the process says of the build before is no answer about the last one", () => withProject(async project => {
  const editor = await project.ready();
  editor.isPrompt = false;
  await project.build();
  await editor.hears(["load", "load"]);
  editor.answer("Build", true, ["nwc.rsp changed."]);
  for (const kind of ["Placed", "Ready", "Restart", "Off", "Failed"]) editor.answer(kind, true, [`Said too late: ${kind}`]);
  await delay(40);
  assert.equal(await project.needed(), "");
  assert.equal(await project.said(), "");
  assert.deepEqual([project.editors.length, editor.killed], [1, []]);

  editor.answer("Loading");
  editor.answer("Build", true, ["a.cs was saved since the build."]);
  await project.asks("a.cs was saved since the build.");
}));

test("the user sees in one line what the page got", () => withProject(async project => {
  const editor = await project.ready();
  const says = async (expected, what) => { await until(async () => expected.test(await project.said()), what); await appendFile(`${project.site}.said`, "-\n"); };
  // The process found it by itself.
  editor.answer("Placed");
  await says(/^NetWasm: The page has the last edit\.\n$/u, "the edit during the build");
  await project.save("a.cs", "three");
  await editor.hears(["load", "changed"]);
  editor.answer("Placed", false, ["a.cs(1,1): warning CS0168: x"]);
  await says(/-\na\.cs\(1,1\): warning CS0168: x\nNetWasm: a\.cs updated in \d+\.\d s\.\n$/u, "one file");
  // An edit with an error, and the file with the fix.
  await project.save("a.cs", "error");
  await editor.hears(["load", "changed", "changed"]);
  editor.answer("Edit", false, ["error"]);
  await says(/-\nerror\n$/u, "the error");
  await project.save("sub/b.cs", "three");
  await editor.hears(["load", "changed", "changed", "changed"]);
  editor.answer("Placed");
  await says(/-\nNetWasm: a\.cs and 1 other file updated in \d+\.\d s\.\n$/u, "both files");
}));

test("a line names no more than one of many files", () => withProject(async project => {
  await project.save("c.cs", "one");
  await project.build({ compiled: ["a.cs", "sub/b.cs", "c.cs"] });
  const editor = await project.editor();
  editor.answer("Ready");
  let heard = ["load"];
  for (const name of ["c.cs", "a.cs", "sub/b.cs"]) {
    await project.save(name, "three");
    await editor.hears(heard = [...heard, "changed"]);
  }
  editor.answer("Placed");
  await until(async () => /^NetWasm: c\.cs and 2 other files updated in /u.test(await project.said()), "three files");
  // What a build has is not counted again.
  await project.save("a.cs", "error");
  await editor.hears([...heard, "changed"]);
  editor.answer("Build", true, ["A definition changed."]);
  await project.build({ compiled: ["a.cs", "sub/b.cs", "c.cs"] });
  await editor.hears([...heard, "changed", "load"]);
  editor.answer("Ready");
  await project.save("c.cs", "four");
  await editor.hears([...heard, "changed", "load", "changed"]);
  editor.answer("Placed");
  await until(async () => /\nNetWasm: c\.cs updated in /u.test(await project.said()), "one file after a build");
}));

test("the process hears of a new C# file", () => withProject(async project => {
  await mkdir(path.join(project.root, "shared", "deep"), { recursive: true });
  for (const name of ["bin", "obj", ".hidden"]) await mkdir(project.at(name));
  await project.build({ folders: [path.join(project.root, "app"), path.join(project.root, "shared"), path.join(project.root, "none")] });
  const editor = await project.editor();
  editor.answer("Ready");
  for (const name of ["bin/x.cs", "obj/x.cs", ".hidden/x.cs", "x.txt"]) await project.save(name, "");
  // The build left it out, as it does again.
  await project.save("left.cs", "two");
  await delay(60);
  assert.equal(await project.needed(), "");

  await project.save("new.cs", "");
  await editor.hears(["load", "files"]);
  await writeFile(path.join(project.root, "shared", "deep", "c.cs"), "");
  await editor.hears(["load", "files", "files"]);
  editor.answer("Placed", false, ["nwc"]);
  await until(async () => (await project.said()).startsWith("nwc\nNetWasm: new.cs and 1 other file updated in "), "the edit");
  // From here on it is a file like any other.
  await project.save("new.cs", "two");
  await editor.hears(["load", "files", "files", "changed"]);
  await rm(project.at("new.cs"));
  await editor.hears(["load", "files", "files", "changed", "changed"]);
  assert.equal(await project.needed(), "");
  editor.answer("Build", true, ["It is gone."]);
  await project.asks(" It is gone.");

  await project.build({ folders: [path.join(project.root, "app"), path.join(project.root, "shared")], compiled: ["a.cs", "sub/b.cs", "../shared/deep/c.cs"] });
  await editor.hears(["load", "files", "files", "changed", "changed", "load"]);
}));

// As a change of the branch does it. A look for new files hears of all that came since the last one, and the process looks at them after the last word.
test("twenty files that come and go at once are a few words, and the last one is after the last file", () => withProject(async project => {
  const editor = await project.ready();
  const names = Array.from({ length: 20 }, (_, number) => `new${number}.cs`);
  await Promise.all(names.map(name => project.save(name, "")));
  await until(() => editor.heard.includes("files\n"), "the new files");
  await delay(150);
  const added = editor.heard.split("\n").filter(word => word === "files").length;
  assert.ok(added <= 3, editor.heard);

  await Promise.all([...names, "sub/b.cs"].map(name => rm(project.at(name))));
  await until(() => editor.heard.endsWith("changed\n"), "the files that went");
  await delay(150);

  assert.ok(editor.heard.split("\n").filter(word => word === "changed").length <= 3, editor.heard);
  assert.equal(editor.heard.split("\n").filter(word => word === "files").length, added);
  assert.equal(await project.needed(), "");
  editor.answer("Placed");
  await until(async () => /^NetWasm: \S+ and 20 other files updated in /u.test(await project.said()), "one line for all");
}, { search: 100 }));

// A build finds the files of the project by itself, and without one the process has to be told again.
test("a process that starts again hears of the new files", () => withProject(async project => {
  const editor = await project.ready();
  await project.save("new.cs", "");
  await editor.hears(["load", "files"]);
  editor.answer("Restart");
  const next = await project.editor(1);
  await next.hears(["load", "files"]);
  next.answer("Ready", false, [], 0);
  next.answer("Placed");
  await until(async () => (await project.said()).startsWith("NetWasm: new.cs updated in "), "the edit");

  await project.build({ compiled: ["a.cs", "sub/b.cs", "new.cs"] });
  await next.hears(["load", "files", "load"]);
  next.answer("Restart");
  await (await project.editor(2)).hears(["load"]);
}));

test("without edits a new C# file needs a build", () => withProject(async project => {
  const editor = await project.ready();
  editor.answer("Off", false, ["A reason."]);
  await until(async () => (await project.said()).includes("A reason."), "the end of the edits");

  await project.save("new.cs", "");

  await project.asks(" new.cs is new.");
}));

test("a C# file is new wherever the .NET SDK takes one", () => withProject(async project => {
  const [elsewhere, own] = [path.join(project.root, "elsewhere"), project.at("artifacts")];
  for (const name of ["Models/bin", "Models/obj", "node_modules", "artifacts/deep"]) await mkdir(project.at(name), { recursive: true });
  await mkdir(path.join(elsewhere, "deep"), { recursive: true });
  await symlink(elsewhere, project.at("linked"), "junction");
  // None ends the search or starts it again: two links that lead to each other, one back to where it is, and one to nothing.
  await mkdir(path.join(project.root, "other"));
  await symlink(path.join(project.root, "other"), path.join(elsewhere, "other"), "junction");
  await symlink(elsewhere, path.join(project.root, "other", "back"), "junction");
  await symlink(project.at("."), path.join(elsewhere, "deep", "back"), "junction");
  await symlink(path.join(project.root, "nowhere"), project.at("broken"), "junction");
  await project.build({ own });
  const editor = await project.editor();
  editor.answer("Ready");
  // Its own obj, wherever the project has it.
  await project.save("artifacts/deep/x.cs", "");
  await delay(60);
  assert.equal(await project.needed(), "");

  const messages = ["load"];
  await editor.hears(messages);
  for (const name of ["Models/bin/c.cs", "Models/obj/d.cs", "node_modules/e.cs", "linked/deep/f.cs"]) {
    await project.save(name, "");
    messages.push("files");
    await editor.hears(messages);
  }
}));

// The obj of a project below this one, whose files this one leaves out, and this project's own obj through a link to a folder above.
for (const [what, prepare, file, expected] of [
  ["that a build writes again", project => mkdir(project.at("Lib/obj"), { recursive: true }), "Lib/obj/Lib.g.cs", 1],
  ["that a link shows a second time", async project => {
    await mkdir(project.at("obj"));
    await symlink(project.root, project.at("above"), "junction");
  }, "obj/App.g.cs", 0],
]) {
  for (const [when, builds] of [["once", 1], ["each time", 5]]) {
    test(`a file ${what} ${when} is new ${expected === 0 ? "never" : "once"}`, () => withProject(async project => {
      await prepare(project);
      await project.save(file, "0");
      await delay(15);
      for (let number = 1; number <= 6; number++) {
        await project.buildAndLoad({ during: () => number > builds ? undefined : project.save(file, `${number}`) });
        await project.tellsOnlyIf(number <= expected);
      }
      // A new file beside it is still one, and so is one that comes back after a build without it.
      await project.save("new.cs", "");
      await project.tellsOnlyIf(true);
      await rm(project.at("new.cs"));
      await project.buildAndLoad();
      await project.tellsOnlyIf(false);
      await project.save("new.cs", "");
      await project.tellsOnlyIf(true);
    }));
  }
}

test("a file is new once, also where the times of files are behind the clock", () => withProject(async project => {
  await project.buildAndLoad();
  await project.save("new.cs", "");
  await project.tellsOnlyIf(true);
  for (let number = 0; number < 2; number++) {
    await project.buildAndLoad({ behind: 2 });
    await project.tellsOnlyIf(false);
  }
}));

test("a new file that goes and comes back while its build runs is new once more", () => withProject(async project => {
  await project.buildAndLoad();
  await project.save("new.cs", "");
  await project.tellsOnlyIf(true);
  for (const isNew of [true, false, false]) {
    await project.buildAndLoad({ during: async () => {
      await rm(project.at("new.cs"));
      await delay(300);
      await project.save("new.cs", "");
    } });
    await project.tellsOnlyIf(isNew);
  }
}));

test("a file that comes while a build runs is new after it", () => withProject(async project => {
  await project.buildAndLoad({ during: () => project.save("new.cs", "") });
  await project.tellsOnlyIf(true);

  // Whether that build was asked for here, or is one that dotnet watch began by itself.
  await project.buildAndLoad({ compiled: ["a.cs", "sub/b.cs", "new.cs"], during: async () => {
    await project.save("second.cs", "");
    await delay(60);
  } });
  await project.tellsOnlyIf(true);
  await project.buildAndLoad({ compiled: ["a.cs", "sub/b.cs", "new.cs", "second.cs"] });
  await rm(project.note);
  await delay(20);
  await project.buildAndLoad({ compiled: ["a.cs", "sub/b.cs", "new.cs", "second.cs"], during: async () => {
    await project.save("third.cs", "");
    await project.asks(" third.cs is new.");
  } });
  await project.tellsOnlyIf(true);
}));

// The process looks at a file that was just saved once more, two seconds later. dotnet watch may run a build by then, for the same save.
for (const [what, isPlaced] of [["a save that the page has", true], ["a save without an answer", false]])
  test(`what a build that runs writes asks for ${isPlaced ? "no other one" : "another one"} after ${what}`, () => withProject(async project => {
    const editor = await project.ready();
    await project.save("a.cs", "two");
    await editor.hears(["load", "changed"]);
    if (isPlaced) {
      editor.answer("Placed");
      await until(async () => /^NetWasm: a\.cs updated in /u.test(await project.said()), "the edit");
    }
    await rm(project.note);
    // Nothing tells when the server has seen that, and a busy machine takes its time.
    await delay(300);
    editor.answer("Build", true, ["nwc.rsp changed."]);
    if (!isPlaced) {
      await project.asks(" nwc.rsp changed.");
      await until(() => isThere(`${project.site}.request`), "the request");
    }
    await delay(30);
    assert.equal(await isThere(`${project.site}.request`), !isPlaced);
    assert.equal(await project.needed() === "", isPlaced);

    // The page gets what was saved meanwhile.
    await project.build();
    await editor.hears(["load", "changed", "load"]);
    editor.answer("Ready");
    await project.save("a.cs", "three");
    await editor.hears(["load", "changed", "load", "changed"]);
  }));

test("a build that the process asks for is asked for once", () => withProject(async project => {
  const editor = await project.ready();
  await project.save("a.cs", "two");
  await editor.hears(["load", "changed"]);
  editor.answer("Build", true, ["A definition changed."]);
  await project.asks(" A definition changed.");
  const asked = await project.needed();
  await project.save("a.cs", "three");
  await delay(60);
  assert.equal(await project.needed(), asked);

  // The same process goes on after the build.
  await writeFile(`${project.site}.request`, "");
  await rm(project.note);
  await delay(20);
  await project.build();
  await editor.hears(["load", "changed", "load"]);
  assert.equal(await isThere(`${project.site}.request`), false);
}));

test("a file that is saved while the project is loaded is told at once", () => withProject(async project => {
  await project.build();
  const editor = await project.editor();
  await editor.hears(["load"]);
  await project.save("a.cs", "two");
  await editor.hears(["load", "changed"]);
}));

test("after a build that failed, a saved file asks for the next one", () => withProject(async project => {
  await project.ready();
  await rm(project.note);
  await delay(30);
  assert.equal(await isThere(`${project.site}.request`), false);
  await project.save("a.cs", "two");
  await until(() => isThere(`${project.site}.request`), "the request");
  // Someone may have built beside dotnet watch, so the page's launcher runs. It looks at no other file.
  await project.asks(" a.cs changed.");
}));

test("another compiler gets another process", () => withProject(async project => {
  const first = await project.ready();
  first.answer("Restart", false, ["The build has another C# compiler."]);
  const second = await project.editor(1);
  await second.hears(["load"]);
  assert.deepEqual(second.variables, ["OF_build1"]);
  assert.equal(first.stdin.writableEnded, true);
  assert.deepEqual(first.killed, []);
  // What the first one still says and how it ends does not matter.
  first.answer("Build", true, ["late"]);
  first.emit("exit");
  await delay(30);
  assert.equal(await project.needed(), "");
}));

test("the user hears of a file that was saved before another process took over", () => withProject(async project => {
  await project.build();
  const first = await project.editor();
  await project.save("a.cs", "two");
  await first.hears(["load", "changed"]);
  first.answer("Restart");
  const second = await project.editor(1);
  await second.hears(["load"]);
  second.answer("Ready");
  second.answer("Placed");
  await until(async () => /^NetWasm: a\.cs updated in \d+\.\d s\.\n$/u.test(await project.said()), "the file");
}));

test("without fast edits each saved file is a build", () => withProject(async project => {
  const editor = await project.ready();
  editor.answer("Off", false, ["The C# compiler writes another assembly."]);
  await until(async () => await project.said() === "NetWasm: The C# compiler writes another assembly. Each edit of a C# file is a build until dotnet watch starts again.\n", "the reason");
  assert.equal(await project.needed(), "");
  assert.equal(editor.stdin.writableEnded, true);
  await project.save("a.cs", "two");
  await project.asks(` ${path.join("a.cs")} changed.`);
  const asked = await project.needed();
  await project.save("sub/b.cs", "two");
  await until(async () => await project.needed() !== asked, "the next request");

  await rm(project.note);
  await delay(20);
  await project.build();
  await delay(60);
  assert.equal(project.editors.length, 1);
}));

test("once a module is needed whole each saved file is a build", () => withProject(async project => {
  const editor = await project.ready();
  await writeFile(`${project.site}.whole`, "browser/App.wasm");
  await until(() => editor.stdin.writableEnded, "the end of the process");
  assert.deepEqual(editor.killed, []);
  // Its end is no failure, and the launcher says what happened.
  editor.emit("exit", 0);
  await delay(50);
  assert.equal(await project.needed(), "");
  assert.equal(await project.said(), "");

  await project.save("a.cs", "two");
  await project.asks("a.cs changed.");
  await project.build();
  await delay(50);
  await project.save("a.cs", "three");
  await until(async () => (await project.needed()).endsWith("a.cs changed."), "the next build");
  assert.equal(project.editors.length, 1);
}));

test("a reason that no build changes ends the fast edits", () => withProject(async project => {
  await project.build();
  const editor = await project.editor();
  // Someone may save during each of a few builds.
  for (let builds = 1; builds < 5; builds++) {
    const before = await project.needed();
    editor.answer("Build", true, ["a.cs was saved while the build ran."]);
    await until(async () => await project.needed() !== before, "a build");
    assert.match(await project.needed(), / a\.cs was saved while the build ran\.$/u);
    await project.build();
    await editor.hears(Array(builds + 1).fill("load"));
    assert.equal(await project.said(), "");
  }
  editor.answer("Build", true, ["a.cs was saved while the build ran."]);
  await until(async () => (await project.said()).startsWith("NetWasm: a.cs was saved while the build ran. Each edit"), "the end");
}));

test("a build that helped before may help again", () => withProject(async project => {
  await project.build();
  const editor = await project.editor();
  editor.answer("Build", true, ["a.cs was saved while the build ran."]);
  await project.asks(" a.cs was saved while the build ran.");
  await project.build();
  await editor.hears(["load", "load"]);
  editor.answer("Ready");
  await project.build();
  await editor.hears(["load", "load", "load"]);
  editor.answer("Build", true, ["b.cs was saved while the build ran."]);
  await project.asks(" b.cs was saved while the build ran.");
  await project.build();
  await editor.hears(["load", "load", "load", "load"]);
  assert.equal(await project.said(), "");
}));

// Whatever goes wrong, the page gets the edit by a build.
for (const [what, breaks, reason] of [
  ["ends", editor => editor.emit("exit"), "The process of the C# compiler ended."],
  ["does not start", editor => editor.emit("error", new Error("ENOENT")), "The process of the C# compiler ended."],
  ["fails", editor => editor.answer("Failed", true, ["System.IO.IOException: no space"]), "System.IO.IOException: no space"],
  ["says something else", editor => editor.stdout.write("Unhandled exception\n"), "Unexpected token"],
  // A program that a generator starts may write there too.
  ["says a value that is no answer", editor => editor.stdout.write("5\n"), "Cannot read properties of undefined"],
  ["says no value", editor => editor.stdout.write("\n"), "Unexpected end of JSON input"],
  ["gives an unknown answer", editor => editor.answer("Later", false, ["soon"]), "soon"],
]) {
  test(`a process that ${what} means a build, and no more edits the second time`, () => withProject(async project => {
    const first = await project.ready();
    await project.save("a.cs", "two");
    await first.hears(["load", "changed"]);
    breaks(first);
    await until(async () => (await project.needed()).includes(`An edit failed: ${reason}`), "the build");
    assert.equal(await project.said(), "");
    // It may be of no mind to end by itself.
    assert.equal(first.stdin.writableEnded, true);
    assert.deepEqual(first.killed, ["SIGKILL"]);

    await project.build();
    breaks(await project.editor(1));
    await until(async () => (await project.said()).startsWith(`NetWasm: The fast edits failed twice: ${reason}`), "the end");
    await project.build();
    await delay(60);
    assert.equal(project.editors.length, 2);
  }));
}

// Nothing in the process can catch the end of its stack or of the memory, and the system may end it.
for (const [when, said] of [["while it opens the project", 0], ["during an edit", 1], ["between two edits", 2]]) {
  test(`a process that is killed ${when} means a build`, () => withProject(async project => {
    const processes = [];
    // It answers the first messages, as many as said here.
    const program = `let said = 0; require("node:readline").createInterface({ input: process.stdin }).on("line", () => {
      if (said++ < ${said}) for (const kind of said === 1 ? ["Loading", "Ready"] : ["Edit"]) console.log(JSON.stringify({ kind, needsBuild: false, lines: ["answer " + said] })); });`;
    await project.stop();
    project.start({}, () => {
      const child = spawn(process.execPath, ["-e", program], { stdio: ["pipe", "pipe", "ignore"] });
      child.lines = "";
      child.stdout.on("data", data => { child.lines += data; });
      processes.push(child);
      return child;
    });
    await project.build();
    const child = await until(() => processes[0], "the process");
    if (said > 0) {
      await until(() => child.lines.includes("Ready"), "the start");
      await project.save("a.cs", "two");
      if (said === 2) await until(() => child.lines.includes("answer 2"), "the first edit");
    }
    await delay(40);
    assert.equal(await project.needed(), "");
    child.kill("SIGKILL");
    await project.asks(" An edit failed: The process of the C# compiler ended.");

    await project.build();
    await until(() => processes.length === 2, "the next process");
  }));
}

test("a build that cannot be asked for is asked for again, and nothing ends the watching", () => withProject(async project => {
  const editor = await project.ready();
  // Nobody can write to a folder, or delete it as a file.
  for (const file of ["needed", "said"]) await rm(`${project.site}.${file}`, { force: true }).then(() => mkdir(`${project.site}.${file}`));
  editor.emit("exit", 1);
  await delay(50);
  for (const file of ["needed", "said"]) await rmdir(`${project.site}.${file}`);
  await project.asks(" An edit failed: The process of the C# compiler ended.");

  await project.build();
  await (await project.editor(1)).hears(["load"]);
  // Once is enough.
  await rm(`${project.site}.needed`);
  await delay(50);
  assert.equal(await project.needed(), "");
}));

test("a save after obj was deleted is a build", () => withProject(async project => {
  const editor = await project.ready();
  await project.save("a.cs", "two");
  await editor.hears(["load", "changed"]);
  editor.answer("Placed");
  await until(async () => (await project.said()).includes(" updated in "), "the edit");
  await rm(path.join(project.root, "obj"), { recursive: true });
  await delay(50);
  await project.save("a.cs", "three");
  await until(() => isThere(`${project.site}.request`), "a build");
  // As after a clean, the launcher may run.
  await project.asks(" a.cs changed.");

  await mkdir(project.edits);
  await project.build();
  await until(() => editor.heard.endsWith("load\n"), "the load");
  assert.equal(await isThere(`${project.site}.request`), false);
}));

test("the folder that is made again is the project's own obj and none behind a link", () => withProject(async project => {
  const obj = path.join(project.root, "obj");
  const other = path.join(project.root, "other");
  // The project keeps its obj on another disk.
  await rename(obj, path.join(project.root, "disk"));
  await symlink(path.join(project.root, "disk"), obj);
  project.site = path.join(obj, "netwasm", "site.json");
  await mkdir(path.dirname(project.site));
  await project.stop();
  project.start();
  const editor = await project.ready();
  await rm(path.dirname(project.site), { recursive: true });
  editor.answer("Edit", false, ["one"]);
  await until(async () => await project.said() === "one\n", "the folder behind the link that the build used");

  for (const target of [other, path.join(project.root, "none")]) {
    await mkdir(other, { recursive: true });
    await unlink(obj);
    await symlink(target, obj);
    editor.answer("Edit", false, ["two"]);
    await delay(50);
    assert.deepEqual([await readdir(other), await isThere(path.join(project.root, "none"))], [[], false]);
  }
  await unlink(obj);
  editor.answer("Edit", false, ["three"]);
  await until(async () => await project.said() === "three\n", "a folder in place of the link, as a build makes it");
}));

test("no folder outside the project's own obj is made again", () => withProject(async project => {
  await project.build({ own: path.join(project.root, "ob") });
  const editor = await project.editor();
  await editor.hears(["load"]);
  await rm(path.join(project.root, "obj"), { recursive: true });
  editor.answer("Edit", false, ["one"]);
  await delay(50);
  assert.equal(await isThere(path.join(project.root, "obj")), false);
}));

test("the folder of a project that is gone stays gone", () => withProject(async project => {
  const editor = await project.ready();
  await rename(project.root, `${project.root}-moved`);
  editor.emit("exit", 1);
  await delay(50);
  assert.equal(await isThere(project.root), false);
  await rename(`${project.root}-moved`, project.root);
}));

test("what an earlier session said may stay", () => withProject(async project => {
  await project.stop();
  await mkdir(`${project.site}.said`);
  project.start();
  const editor = await project.ready();
  await project.save("a.cs", "two");
  await editor.hears(["load", "changed"]);
}));

test("two failures end the fast edits only if the page got no edit in between", () => withProject(async project => {
  const editor = await project.ready();
  editor.emit("exit", 1);
  await project.asks(" An edit failed: The process of the C# compiler ended.");
  await project.build();
  const next = await project.editor(1);
  await next.hears(["load"]);
  next.answer("Ready");
  await project.save("a.cs", "two");
  await next.hears(["load", "changed"]);
  next.answer("Placed");
  await until(async () => (await project.said()).includes(" updated in "), "the edit");
  next.emit("exit", 1);
  await until(async () => (await project.needed()).endsWith(" ended."), "the build");
  await project.build();
  const last = await project.editor(2);
  await last.hears(["load"]);
  assert.doesNotMatch(await project.said(), /failed twice/u);

  last.emit("exit", 1);
  await until(async () => (await project.said()).includes("NetWasm: The fast edits failed twice: "), "the end");
}));

for (const [what, start] of [
  ["memory", () => { throw new Error("spawn ENOMEM"); }],
  // The system has no more pipes. What node gives back then has none.
  ["files", () => Object.assign(new EventEmitter(), { kill: () => false })],
]) {
  test(`without ${what} for the process each edit is a build`, () => withProject(async project => {
    await project.stop();
    project.start({}, start);
    await project.build();
    await until(async () => (await project.needed()).includes("An edit failed: "), "the build");
    await project.build();
    await until(async () => (await project.said()).startsWith("NetWasm: The fast edits failed twice: "), "the end");
    await project.save("a.cs", "two");
    await project.asks(` ${path.join("a.cs")} changed.`);
  }));
}

test("a save that crosses an answer still waits for its own", () => withProject(async project => {
  const editor = await project.ready();
  await project.save("a.cs", "two");
  await editor.hears(["load", "changed"]);
  await project.save("sub/b.cs", "two");
  await editor.hears(["load", "changed", "changed"]);
  editor.answer("Placed", false, [], 1);
  await until(async () => /^NetWasm: a\.cs updated in \d+\.\d s\.\n$/u.test(await project.said()), "the first edit");
  // Only now, as a busy machine can hold up all that comes before for longer.
  project.times.answer = 1000;
  editor.answer("Placed", false, [], 2);
  await until(async () => /\nNetWasm: sub.b\.cs updated in \d+\.\d s\.\n$/u.test(await project.said()), "the second edit");
  await delay(1100);
  assert.equal(await project.needed(), "");

  await project.save("a.cs", "three");
  await editor.hears(["load", "changed", "changed", "changed"]);
  editor.answer("Edit", false, [], 2);
  await project.asks(" An edit failed: The process of the C# compiler does not answer.");
}));

test("a process that does not begin with the last build does not answer", () => withProject(async project => {
  const editor = await project.ready();
  project.times.answer = 1000;
  editor.isPrompt = false;
  await project.build();
  await editor.hears(["load", "load"]);
  editor.answer("Ready");
  await project.asks(" An edit failed: The process of the C# compiler does not answer.");
}));

test("the end of the edits needs a build once a file was saved, whatever the process says", () => withProject(async project => {
  const editor = await project.ready();
  await project.save("a.cs", "two");
  await editor.hears(["load", "changed"]);
  editor.answer("Placed");
  await until(async () => await project.said() !== "", "the edit");
  editor.answer("Off", false, ["The C# compiler writes another assembly."]);
  await project.asks(" The C# compiler writes another assembly.");
}));

test("a process that does not answer means a build", () => withProject(async project => {
  const editor = await project.ready();
  // Without a question there is no hurry.
  await delay(times.answer + 200);
  assert.equal(await project.needed(), "");
  project.times.answer = 1000;
  await project.save("a.cs", "two");
  await editor.hears(["load", "changed"]);
  // It is gone already.
  editor.stdin.emit("error", new Error("EPIPE"));
  await project.asks(" An edit failed: The process of the C# compiler does not answer.");
  assert.deepEqual(editor.killed, ["SIGKILL"]);
}));

test("a note that cannot be read means a build, unless another build ended it", () => withProject(async project => {
  await project.build({ mark: false });
  await until(async () => (await project.needed()).includes("An edit failed: ENOENT"), "the build");
}));

test("a note of a version that names no obj means a build, and the next note counts", () => withProject(async project => {
  await project.build({ own: null });
  await project.asks(" An edit failed: The last build has another version of NetWasm.");
  assert.equal(project.editors.length, 0);
  await project.build();
  await (await project.editor()).hears(["load"]);
}));

test("a build that starts while its note is read is no failure", { skip: process.platform === "win32" }, () => withProject(async project => {
  const [name, pipe] = await makePipe(project);
  await writeFile(project.note, JSON.stringify({ Identity: "gone", Folders: [], OwnFolder: project.root, Variables: { Names: [] } }));
  await delay(40);
  await rm(project.note);
  await pipe.write(project.at("a.cs"));
  await rm(name);
  await pipe.close();
  await delay(40);
  assert.equal(await project.needed(), "");
  assert.equal(await isThere(`${project.site}.request`), false);
}));

test("a session that ends takes the note with it, but not that of a new build", async () => {
  for (const isNew of [false, true]) {
    await withProject(async project => {
      const editor = await project.ready();
      editor.answer("Placed");
      await until(async () => await project.said() !== "", "the edit");
      const stop = project.stop();
      if (isNew) await writeFile(project.note, "the next session's");
      await stop;
      assert.equal(await isThere(project.note), isNew);
      assert.equal(editor.stdin.writableEnded, true);
      assert.equal(await isThere(`${project.site}.said`), false);
      editor.answer("Build", true, ["late"]);
      await delay(20);
      assert.equal(await project.needed(), "");
    });
  }
});

test("a session that ends while it reads the next one's note leaves it there", { skip: process.platform === "win32" }, () => withProject(async project => {
  await project.ready();
  const [name, pipe] = await makePipe(project);
  await writeFile(project.note, "the next session's");
  await delay(40);
  const stop = project.stop();
  await pipe.write(project.at("a.cs"));
  await rm(name);
  await pipe.close();
  await stop;
  assert.equal(await isThere(project.note), true);
  // It cannot read this one, and that is not its concern any more.
  assert.equal(await project.needed(), "");
}));

test("the launchers print what the server says, each line once", async () => {
  const root = await mkdtemp(path.join(tmpdir(), "netwasm-follow-"));
  try {
    const [site, lines] = [path.join(root, "site.json"), []];
    // Nothing was said yet.
    const none = await followServer(site, line => lines.push(line), 5);
    await delay(20);
    await none();
    await writeFile(`${site}.said`, "before\n");
    const stop = await followServer(site, line => lines.push(line), 5);
    await delay(40);
    await appendFile(`${site}.said`, "one\ntwo\nthr");
    await until(() => lines.length === 2, "the lines");
    await appendFile(`${site}.said`, "e");
    await delay(40);
    await appendFile(`${site}.said`, "e\n");
    await until(() => lines.length === 3, "the rest");
    // Another session.
    await writeFile(`${site}.said`, "four\n");
    await until(() => lines.length === 4, "the next session's");
    // Out of a name or a line of source.
    await appendFile(`${site}.said`, "\x1b]0;x\x07\x9b2J\ta\r\nb\u202ec\r<i>\n");
    await stop();
    assert.deepEqual(lines, ["before", "one\ntwo", "three", "four", "\ufffd]0;x\ufffd\ufffd2J\ta\nb\ufffdc\ufffd<i>"]);

    // The server speaks while a build runs, between two launchers.
    await appendFile(`${site}.said`, "five\n");
    const next = await followServer(site, line => lines.push(line), 5);
    await until(() => lines.length === 6, "what no launcher has printed");
    await next();
    assert.equal(lines[5], "five");

    // Something else is there. It is only not shown.
    await rm(`${site}.said`);
    await mkdir(`${site}.said`);
    const other = await followServer(site, line => lines.push(line), 5);
    await delay(20);
    await utimes(`${site}.said`, 1, 1);
    await writeFile(path.join(`${site}.said`, "x".repeat(200)), "");
    await delay(20);
    await other();
    assert.equal(lines.length, 6);
  } finally {
    await rm(root, { recursive: true, force: true });
  }
});

test("the process gets its files, and no variable that loads code into it", async () => {
  const root = await mkdtemp(path.join(tmpdir(), "netwasm-editor-"));
  const before = { ...process.env };
  try {
    // Stands in for dotnet, which has this word first too.
    await writeFile(path.join(root, "exec"), "console.log(JSON.stringify([process.argv.slice(2), process.cwd(), process.env]));");
    const removed = ["DOTNET_STARTUP_HOOKS", "DOTNET_WATCH", "DOTNET_WATCH_ITERATION", "DOTNET_HOTRELOAD_NAMEDPIPE_NAME", "DOTNET_MODIFIABLE_ASSEMBLIES", "DOTNET_NEW_HOOKS", "CORECLR_PROFILER", "COR_PROFILER"];
    const given = ["DOTNET_gcServer", "COMPlus_X", "DOTNET_ROOT", "NETWASM_X", "PLAIN"];
    for (const name of [...removed, ...given]) process.env[name] = "x";
    const child = startEditor({ dotnet: process.execPath, compiler: "csc.runtimeconfig.json", program: "NetWasm.FastEdits.dll", folder: "/edits", directory: root }, ["PATH", "DOTNET_gcServer", "complus_x"]);
    let output = "";
    child.stdout.on("data", data => { output += data; });
    await new Promise(resolve => child.once("close", resolve));
    const [words, folder, environment] = JSON.parse(output);
    assert.deepEqual(words, ["--runtimeconfig", "csc.runtimeconfig.json", "NetWasm.FastEdits.dll", "/edits"]);
    assert.equal(path.basename(folder), path.basename(root));
    for (const name of removed) assert.equal(environment[name], undefined, name);
    for (const name of given) assert.equal(environment[name], "x", name);
  } finally {
    for (const name of Object.keys(process.env)) if (!(name in before)) delete process.env[name];
    Object.assign(process.env, before);
    await rm(root, { recursive: true, force: true });
  }
});
