// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// Checks what the app's own WASI functions return. A value of another type would reach C# as a wrong answer.

const describe = value => value instanceof Promise ? "a promise" : value === null ? "null" : typeof value;

export function check(valid, value, expected) {
  if (!valid) throw new TypeError(`it returned ${describe(value)}, not ${expected}`);
  return value;
}

export const u64 = value =>
  check(typeof value === "bigint" && BigInt.asUintN(64, value) === value, value, "an unsigned 64-bit bigint");
export const string = value => check(typeof value === "string", value, "a string");
export const list = value => check(Array.isArray(value), value, "an array");
export const outcome = value =>
  check(value?.tag === "ok" || value?.tag === "err", value, "{ tag: \"ok\" } or { tag: \"err\", val }");
