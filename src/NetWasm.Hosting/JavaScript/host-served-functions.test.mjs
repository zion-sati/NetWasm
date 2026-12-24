// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT
import assert from "node:assert/strict";
import test from "node:test";
import { pointerSizes, programMemory } from "./host-canonical-memory.test-support.mjs";
import { serveArguments, serveDirectory, serveEnvironment } from "./host-served-environment.mjs";
import { serveFunction, suppliedFunction } from "./host-served-functions.mjs";
import { serveBytes, serveInstant, serveSeed, serveU64 } from "./host-served-values.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

const name = "wasi:clocks/system-clock now";

function serving(serve) {
  const halted = [];
  const host = { serving: undefined, halt: cause => halted.push(cause) };
  return { call: serveFunction(host, name, serve), halted, host };
}

test("the program is marked as waiting only while the function runs", () => {
  let during;
  const { call, halted, host } = serving((...given) => { during = host.serving; return given; });
  assert.deepEqual(call(1, 2n), [1, 2n]);
  assert.deepEqual([during, host.serving, halted], [name, undefined, []]);
});

test("what the function throws ends the session as its cause", () => {
  for (const cause of [new Error("no clock"), "no clock", undefined]) {
    const { call, halted } = serving(() => { throw cause; });
    assert.throws(call, error => {
      assert.ok(error instanceof NetWasmHostError);
      assert.equal(error.message, `${name} failed: ${cause === undefined ? "undefined" : "no clock"}`);
      assert.equal(error.cause, cause);
      assert.deepEqual(halted, [error]);
      return true;
    });
  }
});

test("an engine crash stays the engine's own error", () => {
  const cause = new WebAssembly.RuntimeError("unreachable");
  const { call, halted } = serving(() => { throw cause; });
  assert.throws(call, error => error === cause);
  assert.deepEqual(halted, [cause]);
});

test("a supplied function is called on its module, and a missing one is named", () => {
  const clock = { time: 5n, now() { return this.time; }, resolution: 1n };
  const modules = { "wasi:clocks/system-clock": clock };
  assert.equal(suppliedFunction(modules, "wasi:clocks/system-clock", "now")(), 5n);
  for (const [module, member] of [["wasi:clocks/system-clock", "resolution"], ["wasi:random/random", "now"], ["toString", "call"]]) {
    assert.throws(() => suppliedFunction(modules, module, member), new NetWasmHostError(`modules["${module}"] has no function ${member}`));
  }
});

test("numbers, times and seeds arrive as WASI lays them out", () => {
  assert.equal(serveU64(undefined, () => 2n ** 64n - 1n)(), 2n ** 64n - 1n);
  for (const bits of pointerSizes) {
    const { canonical, core } = programMemory(bits);
    serveInstant(canonical, () => ({ seconds: -2n, nanoseconds: 999_999_999 }))(core(64));
    assert.deepEqual([canonical.view().getBigInt64(64, true), canonical.view().getUint32(72, true)], [-2n, 999_999_999]);
    serveSeed(canonical, () => [1n, 2n ** 64n - 1n])(core(64));
    assert.deepEqual([canonical.view().getBigUint64(64, true), canonical.view().getBigUint64(72, true)], [1n, 2n ** 64n - 1n]);
  }
});

test("random bytes may be fewer than asked for", () => {
  for (const bits of pointerSizes) {
    const { canonical, core, pair } = programMemory(bits);
    const read = (length, answer) => {
      let asked;
      serveBytes(canonical, most => { asked = most; return Uint8Array.from(answer); })(length, core(0));
      return [asked, [...canonical.bytes(...pair(0))]];
    };
    assert.deepEqual(read(4n, [1, 2, 3, 4]), [4n, [1, 2, 3, 4]]);
    assert.deepEqual(read(-1n, [9]), [2n ** 64n - 1n, [9]]);
    assert.deepEqual(read(0n, []), [0n, []]);
  }
});

test("the environment arrives as strings", () => {
  for (const bits of pointerSizes) {
    const { canonical, core, pair, string } = programMemory(bits);
    const strings = count => {
      const [address, length] = pair(0);
      return Array.from({ length: length * count }, (_, index) => string(address + index * canonical.pointerSize * 2));
    };
    serveEnvironment(canonical, () => [["A", "1"], ["B", "é"]])(core(0));
    assert.deepEqual(strings(2), ["A", "1", "B", "é"]);
    serveArguments(canonical, () => ["app", "x"])(core(0));
    assert.deepEqual(strings(1), ["app", "x"]);
    serveDirectory(canonical, () => "/work")(core(0));
    assert.deepEqual([canonical.view().getUint8(0), string(canonical.pointerSize)], [1, "/work"]);
    serveDirectory(canonical, () => undefined)(core(0));
    assert.equal(canonical.view().getUint8(0), 0);
  }
});

test("an answer of another type is refused by what it is", () => {
  const { canonical } = programMemory(32);
  const refused = [
    [serveU64, Promise.resolve(1n), "it returned a promise, not an unsigned 64-bit bigint"],
    [serveU64, 1, "it returned number, not an unsigned 64-bit bigint"],
    [serveU64, -1n, "it returned bigint, not an unsigned 64-bit bigint"],
    [serveInstant, null, /^it returned null, not \{ seconds, nanoseconds \}/],
    [serveInstant, { seconds: 1, nanoseconds: 0 }, /^it returned object/],
    [serveInstant, { seconds: 2n ** 63n, nanoseconds: 0 }, /^it returned object/],
    [serveInstant, { seconds: 1n, nanoseconds: 0.5 }, /^it returned object/],
    [serveInstant, { seconds: 1n, nanoseconds: -1 }, /^it returned object/],
    [serveInstant, { seconds: 1n, nanoseconds: 1_000_000_000 }, /^it returned object/],
    [serveSeed, 1n, "it returned bigint, not an array"],
    [serveSeed, [1n], "it returned object, not two bigints"],
    [serveSeed, [1n, 2], "it returned number, not an unsigned 64-bit bigint"],
    [serveEnvironment, {}, "it returned object, not an array"],
    [serveEnvironment, [["A"]], "it returned undefined, not a string"],
    [serveArguments, [1], "it returned number, not a string"],
    [serveDirectory, null, "it returned null, not a string"],
  ];
  for (const [serve, answer, message] of refused) {
    const call = () => answer;
    assert.throws(() => serve(canonical, call)(0), { name: "TypeError", message });
  }
  for (const answer of [[1, 2], new Uint8Array(3), new Uint8Array(0)]) {
    assert.throws(() => serveBytes(canonical, () => answer)(2n, 0), { message: "it returned object, not a Uint8Array of 1 to 2 bytes" });
  }
});
