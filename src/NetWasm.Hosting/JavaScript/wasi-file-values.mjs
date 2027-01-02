// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The values the file system view and its operations share: outcomes, flags, types and guest paths.

export function ok(val) {
  return Object.freeze({ tag: "ok", val });
}

export function err(code) {
  return Object.freeze({ tag: "err", val: Object.freeze({ tag: code }) });
}

export function flagSet(value, name) {
  return value !== null && typeof value === "object" && value[name] === true;
}

export function typeOf(node) {
  return Object.freeze({ tag: node.kind === "directory" ? "directory" : "regular-file" });
}

// A guest path relative to its directory: "." segments drop, ".." may not leave the
// directory, and an absolute path is not permitted.
export function readRelativePath(path) {
  if (typeof path !== "string" || path.startsWith("/") || path.includes("\0")) return null;
  const segments = [];
  for (const segment of path.split("/")) {
    if (segment === "" || segment === ".") continue;
    if (segment === "..") {
      if (segments.length === 0) return null;
      segments.pop();
    } else {
      segments.push(segment);
    }
  }
  return segments;
}
