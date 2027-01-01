// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The operations of a wasi:filesystem descriptor that not every program with files calls. Each is a function of its own, on
// the view's `actions` and the descriptor, so a bundle carries only those its host names.

import { err, flagSet, ok, readRelativePath, typeOf } from "./wasi-file-values.mjs";

export const appendViaStream = ({ writeStream }, descriptor, data) => writeStream(descriptor, data, null);

export function getType({ readNode }, descriptor) {
  const node = readNode(descriptor);
  return node === null ? err("bad-descriptor") : ok(typeOf(node));
}

export function getFlags({ readState }, descriptor) {
  const state = readState(descriptor);
  if (state === null) return err("bad-descriptor");
  return ok(Object.freeze(state.writable ? { read: true, write: true } : { read: true }));
}

export const setSize = ({ currentPath, hostFiles, withHandle, withWritableFile }, descriptor, size) =>
  withWritableFile(descriptor, node => {
    withHandle(currentPath(node), "r+", file => hostFiles.ftruncateSync(file, Number(BigInt.asUintN(64, size))));
  });

export const syncData = (_, descriptor) => descriptor.sync();
export const advise = (_, descriptor) => descriptor.sync();

export function setTimes({ currentPath, hostCall, hostFiles, readNode }, descriptor, dataAccessTimestamp,
  dataModificationTimestamp) {
  const node = readNode(descriptor);
  if (node === null) return err("bad-descriptor");
  if (node.host === undefined || node.readOnly) return err("read-only");
  return hostCall(() => setHostTimes(hostFiles, currentPath(node), dataAccessTimestamp, dataModificationTimestamp));
}

export const setTimesAt = ({ hostFiles, openHost, withPath }, descriptor, pathFlags, path, dataAccessTimestamp,
  dataModificationTimestamp) =>
  withPath(descriptor, path, true, (directory, segments) => {
    const target = openHost(directory, segments, flagSet(pathFlags, "symlinkFollow"));
    if (typeof target === "string") return err(target);
    setHostTimes(hostFiles, target.host, dataAccessTimestamp, dataModificationTimestamp);
    return ok(undefined);
  });

export const createDirectoryAt = ({ hostChild, hostFiles, withPath }, descriptor, path) =>
  withPath(descriptor, path, true, (directory, segments) => {
    hostFiles.mkdirSync(hostChild(directory, segments));
    return ok(undefined);
  });

export const removeDirectoryAt = ({ hostChild, hostFiles, withPath }, descriptor, path) =>
  withPath(descriptor, path, true, (directory, segments) => {
    hostFiles.rmdirSync(hostChild(directory, segments));
    return ok(undefined);
  });

export const unlinkFileAt = ({ hostChild, hostFiles, withPath }, descriptor, path) =>
  withPath(descriptor, path, true, (directory, segments) => {
    const child = hostChild(directory, segments);
    if (hostFiles.lstatSync(child).isDirectory()) return err("is-directory");
    hostFiles.unlinkSync(child);
    return ok(undefined);
  });

export function renameAt({ hostChild, hostFiles, readNode, withPath }, descriptor, oldPath, newDescriptor, newPath) {
  const destination = readNode(newDescriptor);
  if (destination === null) return err("bad-descriptor");
  if (destination.kind !== "directory") return err("not-directory");
  if (destination.host === undefined || destination.readOnly) return err("read-only");
  const newSegments = readRelativePath(newPath);
  if (newSegments === null || newSegments.length === 0) return err("not-permitted");
  return withPath(descriptor, oldPath, true, (directory, segments) => {
    hostFiles.renameSync(hostChild(directory, segments), hostChild(destination, newSegments));
    return ok(undefined);
  });
}

export function symlinkAt({ hostChild, hostFiles, withPath }, descriptor, oldPath, newPath) {
  if (typeof oldPath !== "string" || oldPath.includes("\0")) return err("invalid");
  return withPath(descriptor, newPath, true, (directory, segments) => {
    hostFiles.symlinkSync(oldPath, hostChild(directory, segments));
    return ok(undefined);
  });
}

export const readlinkAt = ({ hostChild, hostFiles, withPath }, descriptor, path) =>
  withPath(descriptor, path, false, (directory, segments) => {
    if (directory.host === undefined || segments.length === 0) return err("invalid");
    return ok(hostFiles.readlinkSync(hostChild(directory, segments)));
  });

export function isSameObject({ readNode }, descriptor, other) {
  const node = readNode(descriptor);
  return node !== null && node === readNode(other);
}

export const unsupported = ({ readNode }, descriptor) =>
  err(readNode(descriptor) === null ? "bad-descriptor" : "unsupported");

function setHostTimes(hostFiles, path, access, modification) {
  const current = access.tag === "no-change" || modification.tag === "no-change"
    ? hostFiles.statSync(path)
    : null;
  hostFiles.utimesSync(path, newTime(access, current?.atimeMs), newTime(modification, current?.mtimeMs));
}

// A new-timestamp as the seconds utimes takes: unchanged keeps the current time.
function newTime(timestamp, currentMilliseconds) {
  switch (timestamp.tag) {
    case "no-change":
      return currentMilliseconds / 1000;
    case "now":
      return Date.now() / 1000;
    default:
      return Number(timestamp.val.seconds) + timestamp.val.nanoseconds / 1_000_000_000;
  }
}
