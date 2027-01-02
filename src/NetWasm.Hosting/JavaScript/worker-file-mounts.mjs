// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The page side of a worker client's file mounts (#142): what the page mounts reaches every worker
// the client created, and every worker it creates later, each of which keeps its own in-memory
// copy. sync writes each live worker's changes back to what the user picked. A file used in place has no copies, and
// its lock lets one worker in.

export function createWorkerFileMounts() {
  const sessions = new Set();
  const mounts = new Map();
  const each = (action, ...arguments_) => Promise.all([...sessions].map(session => session.files(action, ...arguments_)));

  return Object.freeze({
    // Replays the page's mounts to a worker that is ready; the returned action forgets it.
    async attach(session) {
      for (const [guestPath, { source, options }] of mounts) {
        if (options?.inPlace && sessions.size !== 0) throw onlyOneWorker(guestPath);
        await session.files("mount", guestPath, source, options);
      }
      sessions.add(session);
      return () => { sessions.delete(session); };
    },
    async mount(guestPath, source, options) {
      if (mounts.has(guestPath)) throw new TypeError(`'${guestPath}' is already mounted`);
      if (options?.inPlace && sessions.size > 1) throw onlyOneWorker(guestPath);
      mounts.set(guestPath, { source, options });
      try {
        await each("mount", guestPath, source, options);
      } catch (error) {
        mounts.delete(guestPath);
        throw error;
      }
    },
    async unmount(guestPath) {
      if (!mounts.delete(guestPath)) throw new TypeError(`'${guestPath}' is not mounted`);
      await each("unmount", guestPath);
    },
    async sync(guestPath) {
      if (!mounts.has(guestPath)) throw new TypeError(`'${guestPath}' is not mounted`);
      await each("sync", guestPath);
    },
  });
}

function onlyOneWorker(guestPath) {
  return new TypeError(`'${guestPath}' is used in place, which only one worker at a time can do`);
}
