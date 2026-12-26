// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

// The app's own wasi:filesystem/preopens, bundled into the generated host: a file system of its own in memory, new for each
// session. Below /later its methods answer by promises.

const symbolDispose = Symbol.dispose ?? Symbol.for("dispose");
const fail = tag => { throw Object.assign(new Error(tag), { payload: { tag } }); };
const time = milliseconds => ({ seconds: BigInt(Math.floor(milliseconds / 1000)), nanoseconds: (milliseconds % 1000) * 1_000_000 });

const create = (type, content) => ({ type, content, changed: time(Date.now()) });
const directory = entries => create("directory", new Map(Object.entries(entries)));

// The directory and the name a path ends with.
function locate(node, path) {
  const names = path.split("/").filter(name => name !== "" && name !== ".");
  const last = names.pop();
  for (const name of names) node = (node.type === "directory" ? node.content.get(name) : undefined) ?? fail("no-entry");
  if (node.type !== "directory") fail("not-directory");
  return { directory: node, name: last };
}

// The node of a path. The links are to names beside them.
function find(from, path, follow = true) {
  const { directory: parent, name } = locate(from, path);
  const node = name === undefined ? parent : parent.content.get(name) ?? fail("no-entry");
  return follow && node.type === "symbolic-link" ? find(parent, node.content) : node;
}

const stat = ({ type, content, changed }) => ({
  type: { tag: type }, linkCount: 1n, size: BigInt(content.length ?? content.size), dataModificationTimestamp: changed,
});

const resize = (node, size) => {
  const bytes = new Uint8Array(size);
  bytes.set(node.content.subarray(0, size));
  node.content = bytes;
};

class Descriptor {
  constructor(node) {
    this.node = node;
    globalThis.behaviorState.openFiles++;
  }

  [symbolDispose]() { globalThis.behaviorState.openFiles--; }

  openAt(_pathFlags, path, flags, access) {
    const { directory: parent, name } = locate(this.node, path);
    if (flags.create && name !== undefined && !parent.content.has(name)) {
      parent.content.set(name, create("regular-file", new Uint8Array(0)));
    } else if (flags.exclusive) {
      fail("exist");
    }
    const node = find(this.node, path);
    if (flags.directory && node.type !== "directory") fail("not-directory");
    if (access.write && node.type === "directory") fail("is-directory");
    if (flags.truncate) node.content = new Uint8Array(0);
    return new this.constructor(node);
  }

  stat() { return stat(this.node); }
  statAt({ symlinkFollow }, path) { return stat(find(this.node, path, symlinkFollow)); }
  sync() {}
  setSize(size) { resize(this.node, Number(size)); }

  readViaStream(offset) {
    if (this.node.type !== "regular-file") fail("is-directory");
    return [[this.node.content.slice(Number(offset))], { tag: "ok" }];
  }

  writeViaStream(data, offset) {
    let position = Number(offset);
    for (const chunk of data) {
      if (position + chunk.length > this.node.content.length) resize(this.node, position + chunk.length);
      this.node.content.set(chunk, position);
      position += chunk.length;
    }
    this.node.changed = time(Date.now());
    return { tag: "ok" };
  }

  readDirectory() {
    return [[...this.node.content].map(([name, { type }]) => ({ name, type: { tag: type } })), { tag: "ok" }];
  }

  createDirectoryAt(path) { this.add(path, directory({})); }
  symlinkAt(target, path) { this.add(path, create("symbolic-link", target)); }
  readlinkAt(path) { return find(this.node, path, false).content; }
  unlinkFileAt(path) { this.remove(path); }

  removeDirectoryAt(path) {
    if (find(this.node, path, false).content.size > 0) fail("not-empty");
    this.remove(path);
  }

  renameAt(from, target, to) {
    const node = find(this.node, from, false);
    this.remove(from);
    const { directory: parent, name } = locate(target.node, to);
    parent.content.set(name, node);
  }

  setTimesAt({ symlinkFollow }, path, _access, changed) {
    if (changed.tag === "timestamp") find(this.node, path, symlinkFollow).changed = changed.val;
  }

  add(path, node) {
    const { directory: parent, name } = locate(this.node, path);
    if (parent.content.has(name)) fail("exist");
    parent.content.set(name, node);
  }

  remove(path) {
    find(this.node, path, false);
    const { directory: parent, name } = locate(this.node, path);
    parent.content.delete(name);
  }
}

// The files of an app that has to ask for them: opening one and its status come later, or once the gate of the cases opens.
const later = answer => Promise.resolve(globalThis.behaviorState.gate).then(answer);

class LaterDescriptor extends Descriptor {
  openAt(...request) { return globalThis.behaviorState.lateFile = later(() => super.openAt(...request)); }
  stat() { return later(() => super.stat()); }
  statAt(...request) { return later(() => super.statAt(...request)); }
}

(globalThis.behaviorState ??= {}).ownFiles = true;

export const getDirectories = () => [
  [new Descriptor(directory({ tmp: directory({}) })), "/"],
  [new LaterDescriptor(directory({ "a.txt": create("regular-file", new Uint8Array(0)), work: directory({}) })), "/later"],
];
