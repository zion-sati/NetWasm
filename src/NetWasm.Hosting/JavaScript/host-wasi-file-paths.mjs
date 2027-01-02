// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The functions of wasi:filesystem that name a file or have one open, for createFileSystem's files. Each generated line
// calls the one it needs.

import { readStoredText, readText } from "./host-canonical-text.mjs";
import { descriptorFlags, openFlags, pathFlags, readFlags, readTimestampChange, writeStatus } from "./host-wasi-file-types.mjs";

const statusOffset = 8;

export const getDirectories = ({ canonical, handles, getDirectories: list }) => result => {
  const { pointerSize } = canonical;
  canonical.writeList(canonical.toNumber(result), list(), pointerSize * 3, (address, [descriptor, path]) => {
    canonical.view().setInt32(address, handles.acquire(descriptor), true);
    canonical.writeString(address + pointerSize, path);
  });
};

export const dropDescriptor = ({ handles }) => descriptor => handles.release(descriptor);

export const openAt = ({ canonical, handles, run }) => (parameters, result) => {
  const { pointerSize, toNumber } = canonical;
  const address = toNumber(parameters);
  const view = canonical.view();
  return run(result, view.getInt32(address, true), "openAt", [
    readFlags(pathFlags, view.getUint8(address + 4)),
    readStoredText(canonical, address + 8),
    readFlags(openFlags, view.getUint8(address + 8 + pointerSize * 2)),
    readFlags(descriptorFlags, view.getUint8(address + 9 + pointerSize * 2)),
  ], pointerSize, (target, descriptor) => canonical.view().setInt32(target, handles.acquire(descriptor), true));
};

export const stat = ({ canonical, run }) => (descriptor, result) =>
  run(result, descriptor, "stat", [], statusOffset, writeStatus(canonical));

export const statAt = ({ canonical, run }) => (descriptor, flags, path, length, result) =>
  run(result, descriptor, "statAt",
    [readFlags(pathFlags, flags), readText(canonical, canonical.toNumber(path), canonical.toNumber(length))],
    statusOffset, writeStatus(canonical));

export const sync = ({ canonical, run }) => (descriptor, result) => run(result, descriptor, "sync", [], canonical.pointerSize);

export const setSize = ({ canonical, run }) => (descriptor, size, result) =>
  run(result, descriptor, "setSize", [BigInt.asUintN(64, size)], canonical.pointerSize);

const change = (method, write) => ({ canonical, run }) => (directory, path, length, result) =>
  run(result, directory, method, [readText(canonical, canonical.toNumber(path), canonical.toNumber(length))],
    canonical.pointerSize, write?.(canonical));

export const createDirectoryAt = /* @__PURE__ */ change("createDirectoryAt");
export const removeDirectoryAt = /* @__PURE__ */ change("removeDirectoryAt");
export const unlinkFileAt = /* @__PURE__ */ change("unlinkFileAt");
export const readlinkAt = /* @__PURE__ */ change("readlinkAt", canonical => canonical.writeString);

export const renameAt = ({ canonical, handles, run }) => (parameters, result) => {
  const { pointerSize } = canonical;
  const address = canonical.toNumber(parameters);
  const view = canonical.view();
  return run(result, view.getInt32(address, true), "renameAt", [
    readStoredText(canonical, address + pointerSize),
    handles.get(view.getInt32(address + pointerSize * 3, true)),
    readStoredText(canonical, address + pointerSize * 4),
  ], pointerSize);
};

export const symlinkAt = ({ canonical, run }) => (parameters, result) => {
  const { pointerSize } = canonical;
  const address = canonical.toNumber(parameters);
  return run(result, canonical.view().getInt32(address, true), "symlinkAt",
    [readStoredText(canonical, address + pointerSize), readStoredText(canonical, address + pointerSize * 3)], pointerSize);
};

export const setTimesAt = ({ canonical, run }) => (parameters, result) => {
  const { pointerSize } = canonical;
  const address = canonical.toNumber(parameters);
  const times = address + 8 + pointerSize * 2;
  const view = canonical.view();
  return run(result, view.getInt32(address, true), "setTimesAt", [
    readFlags(pathFlags, view.getUint8(address + 4)),
    readStoredText(canonical, address + 8),
    readTimestampChange(view, times),
    readTimestampChange(view, times + 24),
  ], pointerSize);
};
