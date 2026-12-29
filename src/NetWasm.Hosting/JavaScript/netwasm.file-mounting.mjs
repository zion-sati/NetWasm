// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Mounts what the user picked into a browser host's in-memory files (memory-file-tree.mjs):
// - a File or Blob, read-only: in a worker it is read in place (readBlobSync, FileReaderSync),
//   on the page it is copied in when mounted;
// - a FileSystemFileHandle or FileSystemDirectoryHandle (the Origin Private File System's root
//   among them), read-write: copied in when mounted and written back by sync();
// - in a worker, a file of the origin private file system, read-write where it is (openInPlace).
//
// Most programs that use files never have one mounted, so a page, worker or command host loads this module at its first
// mount. The build publishes it beside them as it stands, so it imports nothing.

export function createFileMounting({ mounts, nodes }, options) {
  const { directory, file, memoryContents, readPath, root } = nodes;

  // Makes the parents of a mount point, as `mkdir -p` would.
  function place(guestPath, node) {
    const segments = readPath(guestPath);
    if (segments.length === 0) throw new TypeError("a mount needs a path below /");
    let parent = root;
    for (const segment of segments.slice(0, -1)) {
      let next = parent.children.get(segment);
      if (next === undefined) {
        next = directory();
        next.parentNode = parent;
        next.nameInParent = segment;
        parent.children.set(segment, next);
      }
      if (next.kind !== "directory") throw new TypeError(`'${guestPath}' is not below a directory`);
      parent = next;
    }
    const name = segments.at(-1);
    if (parent.children.has(name)) throw new TypeError(`'${guestPath}' is already in use`);
    node.parentNode = parent;
    node.nameInParent = name;
    parent.children.set(name, node);
  }

  async function load(source, guestPath) {
    if (isBlob(source)) {
      const node = options.readBlobSync === null
        ? file(memoryContents(new Uint8Array(await source.arrayBuffer())))
        : file(blobContents(source, options.readBlobSync));
      node.readOnly = true;
      if (typeof source.lastModified === "number") node.mtimeMs = source.lastModified;
      return node;
    }
    if (isHandle(source, "file")) {
      const picked = await source.getFile();
      const node = file(memoryContents(new Uint8Array(await picked.arrayBuffer())));
      node.handle = source;
      node.mtimeMs = picked.lastModified;
      return node;
    }
    if (isHandle(source, "directory")) return loadDirectory(source);
    throw new TypeError(`'${guestPath}' must mount a File, Blob, FileSystemFileHandle or FileSystemDirectoryHandle`);
  }

  async function openWhereItIs(handle, guestPath) {
    if (options.openInPlace === null) throw new TypeError(`'${guestPath}' can be used in place only by an app in a worker`);
    const contents = await options.openInPlace(handle, guestPath);
    const node = file(contents);
    node.mtimeMs = contents.lastModified;
    return node;
  }

  async function loadDirectory(handle) {
    const node = directory();
    node.handle = handle;
    for await (const [name, child] of handle.entries()) {
      const loaded = child.kind === "directory" ? await loadDirectory(child) : await load(child, name);
      loaded.parentNode = node;
      loaded.nameInParent = name;
      node.children.set(name, loaded);
    }
    return node;
  }

  // Writes a mounted handle's tree back: changed files, new directories and files, and
  // removed entries. Links have no handle form and are left out, as is what is mounted below: it is not the tree's.
  async function save(node, handle) {
    if (node.kind === "file") {
      if (!node.dirty) return;
      if (typeof handle.createWritable !== "function") {
        throw new TypeError("this browser cannot write a file handle back (no createWritable)");
      }
      const stream = await handle.createWritable();
      await stream.write(node.contents.slice());
      await stream.close();
      node.dirty = false;
      return;
    }
    const present = new Set();
    for await (const [name] of handle.entries()) present.add(name);
    for (const name of present) {
      const child = node.children.get(name);
      if (child === undefined || child.kind === "link") await handle.removeEntry(name, { recursive: true });
    }
    for (const [name, child] of node.children) {
      if (child.kind === "link" || child.mount !== undefined) continue;
      const childHandle = child.kind === "directory"
        ? await handle.getDirectoryHandle(name, { create: true })
        : await handle.getFileHandle(name, { create: true });
      if (child.kind === "file" && !present.has(name)) child.dirty = true;
      await save(child, childHandle);
    }
    node.dirty = false;
  }

  return Object.freeze({
    // Mounts what the user picked at a canonical absolute path; the promise settles once it is
    // in place, so the guest sees it from its next file call.
    async mount(guestPath, source, mountOptions = {}) {
      readPath(guestPath);
      assertMountOptions(mountOptions);
      if (mounts.has(guestPath)) throw new TypeError(`'${guestPath}' is already mounted`);
      const node = await (mountOptions.inPlace ? openWhereItIs : load)(source, guestPath);
      node.mount = source;
      try {
        place(guestPath, node);
      } catch (error) {
        node.contents?.close?.();
        throw error;
      }
      mounts.set(guestPath, node);
    },
    // Writes a handle mount's changes back to what the user picked.
    async sync(guestPath) {
      const node = mounts.get(guestPath);
      if (node === undefined) throw new TypeError(`'${guestPath}' is not mounted`);
      if (node.contents?.flush !== undefined) return node.contents.flush();
      if (node.handle === undefined) throw new TypeError(`'${guestPath}' is read-only`);
      await save(node, node.handle);
    },
  });
}

function isBlob(value) {
  return typeof Blob === "function" && value instanceof Blob;
}

function isHandle(value, kind) {
  return value !== null && typeof value === "object" && value.kind === kind
    && typeof value.getFile === (kind === "file" ? "function" : "undefined")
    && (kind === "file" || typeof value.entries === "function");
}

// What the user picked, read where it is.
function blobContents(blob, readBlobSync) {
  return {
    size: () => blob.size,
    read(target, position) {
      const start = Math.min(position, blob.size);
      const bytes = readBlobSync(blob, start, Math.min(start + target.byteLength, blob.size));
      target.set(bytes);
      return bytes.byteLength;
    },
  };
}

// A misspelled option would copy a file that should stay in its place.
function assertMountOptions(value) {
  if (value === null || typeof value !== "object" || Object.keys(value).some(key => key !== "inPlace")
      || !["boolean", "undefined"].includes(typeof value.inPlace)) {
    throw new TypeError("the options of a mount are { inPlace?: boolean }");
  }
}
