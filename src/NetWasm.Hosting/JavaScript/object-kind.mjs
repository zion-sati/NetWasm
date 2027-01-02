// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// The name of an object's built-in kind, such as "Uint8Array". Unlike `instanceof`, it knows an object of another realm, such
// as a frame's.
export const objectKind = value => Object.prototype.toString.call(value).slice("[object ".length, -1);
