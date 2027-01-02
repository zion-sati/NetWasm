// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A file of the origin private file system that a worker reads and writes where it is. Its handle locks the file until
// `close`.

export async function openInPlace(handle, guestPath) {
  if (handle?.kind !== "file" || typeof handle.createSyncAccessHandle !== "function") {
    throw new TypeError(`'${guestPath}' must be a FileSystemFileHandle to be used in place`);
  }
  const { lastModified } = await handle.getFile();
  let access;
  try {
    access = await handle.createSyncAccessHandle();
  } catch (cause) {
    throw new Error(cause.name === "NoModificationAllowedError"
      ? `'${guestPath}' is in use: another tab, worker or mount has the file open`
      : `'${guestPath}' cannot be used in place: only a file of the origin private file system can`, { cause });
  }
  return {
    lastModified,
    size: () => attempt(() => access.getSize()),
    read: (target, at) => attempt(() => access.read(target, { at })),
    write: (source, at) => attempt(() => access.write(source, { at })),
    truncate: length => attempt(() => access.truncate(length)),
    flush: () => attempt(() => access.flush()),
    close() {
      try {
        access.flush();
      } finally {
        access.close();
      }
    },
  };
}

// The program gets an error of the file system, as from Node.js.
function attempt(work) {
  try {
    return work();
  } catch (cause) {
    const code = cause.name === "QuotaExceededError" ? "ENOSPC" : "EIO";
    throw Object.assign(new Error(code, { cause }), { code });
  }
}
