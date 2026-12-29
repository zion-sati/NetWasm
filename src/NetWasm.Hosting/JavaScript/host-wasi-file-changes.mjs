// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The functions of wasi:filesystem that change what a directory or a file has, for createFileSystem's files. They read the
// program's arguments as host-wasi-file-paths.mjs does for files the app serves, and bring the operation they call, which
// a program that does not import them leaves out.

import * as paths from "./host-wasi-file-paths.mjs";
import * as operations from "./wasi-file-operations.mjs";

const withOperation = (serve, operation) => files => serve({
  ...files,
  run: (result, descriptor, _, given, offset, writeValue) =>
    files.runOperation(result, descriptor, operation, given, offset, writeValue),
});

export const createDirectoryAt = /* @__PURE__ */ withOperation(paths.createDirectoryAt, operations.createDirectoryAt);
export const readlinkAt = /* @__PURE__ */ withOperation(paths.readlinkAt, operations.readlinkAt);
export const removeDirectoryAt = /* @__PURE__ */ withOperation(paths.removeDirectoryAt, operations.removeDirectoryAt);
export const renameAt = /* @__PURE__ */ withOperation(paths.renameAt, operations.renameAt);
export const setSize = /* @__PURE__ */ withOperation(paths.setSize, operations.setSize);
export const setTimesAt = /* @__PURE__ */ withOperation(paths.setTimesAt, operations.setTimesAt);
export const symlinkAt = /* @__PURE__ */ withOperation(paths.symlinkAt, operations.symlinkAt);
export const unlinkFileAt = /* @__PURE__ */ withOperation(paths.unlinkFileAt, operations.unlinkFileAt);
