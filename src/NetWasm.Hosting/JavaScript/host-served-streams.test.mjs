// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { pointerSizes, programMemory } from "./host-canonical-memory.test-support.mjs";
import { serveFunction } from "./host-served-functions.mjs";
import { createServedInput, serveInput } from "./host-served-input.mjs";
import { createWaitables } from "./host-waitables.mjs";
import { createServedOutput, serveOutput } from "./host-served-output.mjs";

const name = "wasi:cli/stdout writeViaStream";
const text = bytes => new TextDecoder().decode(bytes);
const turn = () => new Promise(resolve => { setImmediate(resolve); });

function output(bits, writeViaStream) {
  const { canonical, core } = programMemory(bits);
  const failures = [];
  const host = { closing: [], fail: cause => failures.push(cause), halt: cause => failures.push(cause), serving: undefined };
  const stdout = createServedOutput(host, canonical);
  const start = serveFunction(host, name, serveOutput(stdout, writeViaStream));
  const write = value => {
    canonical.bytes(64, value.length).set(new TextEncoder().encode(value));
    return stdout.write(2, core(64), core(value.length));
  };
  const result = () => {
    canonical.bytes(128, 3).fill(9);
    assert.equal(stdout.readResult(3, core(128)), 0);
    return [...canonical.bytes(128, 3)];
  };
  return { close: () => host.closing.forEach(end => end()), failures, result, start, stdout, write };
}

test("an app's own output gets what C# writes, in order, until the session closes", async () => {
  for (const bits of pointerSizes) {
    const seen = [];
    const { close, failures, result, start, stdout, write } = output(bits, async data => {
      for await (const chunk of data) seen.push(text(chunk));
      seen.push("ended");
      return { tag: "ok" };
    });
    assert.notEqual(Number(stdout.open() & 0xffff_ffffn), Number(stdout.open() >> 32n));
    assert.equal(start(1), 3);
    assert.deepEqual([write("hello"), write("again")], [5 << 4, 5 << 4]);
    await turn();
    assert.deepEqual(seen, ["hello", "again"]);
    close();
    await turn();
    assert.deepEqual([seen.at(-1), result(), failures], ["ended", [0, 0, 9], []]);
    stdout.drop(3);
  }
});

test("an app's own output that fails or stops reading is a closed pipe to C#", async () => {
  const readers = [
    [() => ({ tag: "err", val: "pipe" }), 1],
    [async data => { for await (const chunk of data) if (chunk) break; return { tag: "ok" }; }, 0],
  ];
  for (const [reader, discriminant] of readers) {
    const { failures, result, start, write } = output(32, reader);
    start(1);
    write("a");
    await turn();
    assert.deepEqual([write("b"), result(), failures], [1, [discriminant, 0, 9], []]);
  }
});

test("an app's own output that throws or answers something else ends the session", async () => {
  const cause = new Error("no console");
  const thrown = output(32, () => { throw cause; });
  assert.throws(() => thrown.start(1), { message: `${name} failed: no console`, cause });
  for (const [reader, message] of [
    [async () => { throw cause; }, `${name} failed: no console`],
    [async () => {}, `${name} failed: it returned undefined, not { tag: "ok" } or { tag: "err", val }`],
  ]) {
    const { failures, start } = output(32, reader);
    start(1);
    await turn();
    assert.deepEqual(failures.map(failure => failure.message), [message]);
  }
});

function input(bits, answer) {
  const { canonical, core } = programMemory(bits);
  const waitables = createWaitables(canonical);
  waitables.observe(() => {});
  const other = waitables.add({ abandon() { throw new Error("another wait ended"); } });
  const stdin = createServedInput(canonical, waitables);
  serveInput(stdin, () => answer)(core(32));
  const stream = canonical.view().getInt32(32, true);
  assert.notEqual(stream, other);
  const read = length => {
    const status = stdin.read(stream, core(64), core(length));
    return status > 1 ? text(canonical.bytes(64, status >> 4).slice()) : status;
  };
  const result = () => {
    canonical.bytes(128, 3).fill(9);
    assert.equal(stdin.readResult(2, core(128)), 0);
    return [...canonical.bytes(128, 3)];
  };
  // What C# does with a blocked read: 0 is no event, for which it throws.
  const wait = () => {
    const set = waitables.createSet();
    waitables.join(stream, set);
    const code = waitables.waitInPlace(set, core(160));
    waitables.join(stream, 0);
    return code;
  };
  return { read, result, stdin, wait, waitable: () => waitables.find(stream) };
}

test("an app's own input is read in the pieces C# asks for", () => {
  for (const bits of pointerSizes) {
    const { read, result, stdin } = input(bits, [["", "hello", " ", "you"].map(part => new TextEncoder().encode(part)), { tag: "ok" }]);
    assert.deepEqual([read(3), read(3), read(9), read(9), read(9)], ["hel", "lo", " ", "you", 1]);
    assert.deepEqual(result(), [0, 9, 9]);
    stdin.drop(2);
  }
  assert.equal(input(32, [[104, [105]], { tag: "ok" }]).read(2), "h");
});

test("how an app's own input ended reaches C#, unless it is a promise", () => {
  for (const [ending, expected] of [
    [{ tag: "err", val: "io" }, [1, 0, 9]],
    [{ tag: "err", val: "pipe" }, [1, 2, 9]],
    [Promise.resolve({ tag: "err", val: "pipe" }), [0, 9, 9]],
  ]) {
    const { read, result } = input(32, [[], ending]);
    assert.deepEqual([read(1), result()], [1, expected]);
  }
  assert.throws(() => input(32, [[], undefined]).result(), { message: /^it returned undefined, not \{ tag: "ok" \}/ });
  assert.throws(() => input(32, [[], { tag: "err", val: "gone" }]).result(), { message: /not an error of io, illegal-byte-sequence or pipe$/ });
});

test("input that is not there yet is never waited for, and input C# leaves is told", () => {
  const { read, stdin, wait, waitable } = input(32, [{ async *[Symbol.asyncIterator]() {} }, { tag: "ok" }]);
  assert.deepEqual([read(1), wait(), read(1)], [-1, 0, -1]);
  stdin.end();
  assert.throws(waitable, WebAssembly.RuntimeError);
  let returned = 0;
  const source = { [Symbol.iterator]: () => ({ next: () => ({ done: false, value: 1 }), return() { returned++; return {}; } }) };
  input(32, [source, { tag: "ok" }]).stdin.end();
  input(32, [[1], { tag: "ok" }]).stdin.end();
  assert.equal(returned, 1);
  assert.throws(() => input(32, 5), { message: "it returned number, not an array" });
});
