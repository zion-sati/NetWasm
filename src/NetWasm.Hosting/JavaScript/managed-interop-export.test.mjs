// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";

import {
  createManagedExports,
  createManagedInteropExport,
} from "./managed-interop-export.mjs";
import { createInteropHandleTable } from "./interop-handle-table.mjs";
import { NetWasmHostError, NetWasmManagedError } from "./managed-errors.mjs";
import { createValueArrayStaging } from "./value-array-staging.mjs";

const minimalModule = new Uint8Array([
  0x00, 0x61, 0x73, 0x6d, 0x01, 0x00, 0x00, 0x00,
  0x01, 0x05, 0x01, 0x60, 0x00, 0x01, 0x7f,
  0x03, 0x02, 0x01, 0x00,
  0x07, 0x07, 0x01, 0x03, 0x72, 0x75, 0x6e, 0x00, 0x00,
  0x0a, 0x06, 0x01, 0x04, 0x00, 0x41, 0x07, 0x0b,
]);

const reporter = (event = null) => ({ consumeTerminalEvent: () => event });
const descriptor = (overrides = {}) => ({
  name: "run", parameters: [], result: "i32", ...overrides,
});
const memory = new WebAssembly.Memory({ initial: 1 });
const targetLayout = {
  managedReferenceSize: 4,
  stringLengthOffset: 4,
  stringDataOffset: 8,
  arrayLengthOffset: 4,
  arrayDataPointerOffset: 8,
  spanReferenceOffset: 0,
  spanLengthOffset: 4,
};
// The runtime's allocator over a memory, as the staging the session gives an export: blocks from a bump pointer,
// with every freed block recorded.
function stagingOver(stagingMemory, start = 4096) {
  let next = start;
  const freed = [];
  const runtime = {
    native_alloc(size) { const address = next; next += size; return address; },
    native_free(address) { freed.push(address); },
  };
  const staging = createValueArrayStaging({
    getInstance: () => ({ exports: runtime }), getMemory: () => stagingMemory,
    runtimeModules: {}, target: "wasm32",
  });
  return { staging, freed, read: (address, constructor, length) =>
    [...new constructor(stagingMemory.buffer.slice(address, address + length * constructor.BYTES_PER_ELEMENT))] };
}

const request = (overrides = {}) => ({
  descriptor: descriptor(),
  exceptionReporter: reporter(),
  getMemory: () => memory,
  handles: createInteropHandleTable(),
  instance: { exports: { run: () => 7 } },
  target: "wasm32",
  targetLayout,
  consumeExceptionPayload(handle) { assert.equal(handle, 0); return null; },
  ...overrides,
});

test("retains the low-level managed-export compatibility boundary", async () => {
  const { instance } = await WebAssembly.instantiate(minimalModule);
  const exports = createManagedExports(instance, ["run"]);
  assert.equal(Object.isFrozen(exports), true);
  assert.equal(exports.run(), 7);
  assert.throws(() => createManagedExports({}, ["run"]), /WebAssembly.Instance/);
  assert.throws(() => createManagedExports(instance, null), /array/);
  assert.throws(() => createManagedExports(instance, ["missing"]), /not a function/);
});

// An argument a caller leaves undefined crosses as null for a string, an object or an array.
test("passes undefined reference arguments as null", () => {
  for (const type of ["string", "object"]) {
    const handles = createInteropHandleTable();
    const invoke = createManagedInteropExport(request({
      descriptor: descriptor({ parameters: [type], result: "i32" }),
      handles,
      instance: { exports: { run(handle) { assert.equal(handle, 0, type); return 5; } } },
    }));
    assert.equal(invoke(undefined), 5, type);
    assert.equal(invoke(), 5, type);
    assert.equal(handles.count, 0, type);
  }
  // A null number array is no block and length -1.
  const { staging, freed } = stagingOver(new WebAssembly.Memory({ initial: 1 }));
  const invoke = createManagedInteropExport(request({
    descriptor: descriptor({ parameters: ["bytes"], result: "i32" }),
    instance: { exports: { run(address, length) { assert.deepEqual([address, length], [0, -1]); return 5; } } },
    staging,
  }));
  assert.equal(invoke(undefined), 5);
  assert.equal(invoke(), 5);
  assert.deepEqual(freed, []);
});

test("adapts synchronous scalar and void managed exports", () => {
  const scalar = createManagedInteropExport(request({
    descriptor: descriptor({ parameters: ["bool", "char"], result: "u32" }),
    instance: { exports: { run: (boolean, character) => boolean + character } },
  }));
  assert.equal(Object.isFrozen(scalar), true);
  assert.equal(scalar(true, "A"), 66);
  // An argument left out crosses as its parameter's default, as on .NET; one too many is an error.
  assert.equal(scalar(true), 1);
  assert.equal(scalar(), 0);
  assert.throws(() => scalar(true, "A", 3), /argument count/);

  const voidExport = createManagedInteropExport(request({
    descriptor: descriptor({ result: "void" }),
    instance: { exports: { run: () => 99 } },
  }));
  assert.equal(voidExport(), undefined);
});

test("copies synchronous strings after memory growth and releases argument handles", () => {
  const exportMemory = new WebAssembly.Memory({ initial: 1 });
  const handles = createInteropHandleTable();
  const result = "copied:\ud800Ω";
  const reference = 65_536;
  const invoke = createManagedInteropExport(request({
    descriptor: descriptor({ parameters: ["string"], result: "string" }),
    getMemory: () => exportMemory,
    handles,
    instance: { exports: {
      run(handle) {
        assert.equal(handles.get(handle), "input\0\udc00");
        exportMemory.grow(1);
        const view = new DataView(exportMemory.buffer);
        view.setInt32(reference + targetLayout.stringLengthOffset, result.length, true);
        for (let index = 0; index < result.length; index++) {
          view.setUint16(
            reference + targetLayout.stringDataOffset + index * 2,
            result.charCodeAt(index),
            true);
        }
        return reference;
      },
    } },
  }));
  assert.equal(invoke("input\0\udc00"), result);
  assert.equal(handles.count, 0);

  const failing = createManagedInteropExport(request({
    descriptor: descriptor({ parameters: ["string"] }),
    handles,
    instance: { exports: {
      run() { throw new Error("failure"); },
      exception_get_active: () => 0,
    } },
  }));
  assert.throws(() => failing("temporary"), NetWasmManagedError);
  assert.equal(handles.count, 0);
  assert.throws(() => invoke(42), /string or null/);
});

// A number array argument is staged in linear memory: the export receives the block's address and the array's
// length, and the managed code it enters copies the block and frees it, so the host keeps no handle and frees
// nothing once the call starts.
test("stages synchronous byte arrays and copies byte array results out", () => {
  const exportMemory = new WebAssembly.Memory({ initial: 1 });
  const { staging, freed, read } = stagingOver(exportMemory);
  const handles = createInteropHandleTable();
  const reference = 256;
  const dataAddress = 512;
  const received = [];
  const invoke = createManagedInteropExport(request({
    descriptor: descriptor({ parameters: ["bytes"], result: "bytes" }),
    getMemory: () => exportMemory,
    handles,
    instance: { exports: {
      run(address, length) {
        received.push(read(address, Uint8Array, length));
        const view = new DataView(exportMemory.buffer);
        view.setInt32(reference + targetLayout.arrayLengthOffset, 3, true);
        view.setUint32(reference + targetLayout.arrayDataPointerOffset, dataAddress, true);
        new Uint8Array(exportMemory.buffer, dataAddress, 3).set([9, 8, 7]);
        return reference;
      },
    } },
    staging,
  }));

  const result = invoke(Uint8Array.of(1, 2, 255));
  assert.deepEqual(result, Uint8Array.of(9, 8, 7));
  assert.notEqual(result.buffer, exportMemory.buffer);
  new Uint8Array(exportMemory.buffer, dataAddress, 3).fill(0);
  assert.deepEqual(result, Uint8Array.of(9, 8, 7));
  // A plain array is copied into the element type's typed array; an empty one needs no block.
  assert.deepEqual(invoke([1, 2, 255]), Uint8Array.of(9, 8, 7));
  assert.deepEqual(invoke([]), Uint8Array.of(9, 8, 7));
  assert.deepEqual(received, [[1, 2, 255], [1, 2, 255], []]);
  assert.equal(handles.count, 0);
  assert.deepEqual(freed, []);
  assert.throws(() => invoke("text"), /Uint8Array, an array, or null/);
});

test("stages typed arrays with their own element types and copies typed results out", () => {
  const exportMemory = new WebAssembly.Memory({ initial: 1 });
  const { staging, read } = stagingOver(exportMemory);
  const reference = 256;
  const dataAddress = 512;
  const received = [];
  const invoke = createManagedInteropExport(request({
    descriptor: descriptor({ parameters: ["i32[]"], result: "f64[]" }),
    getMemory: () => exportMemory,
    instance: { exports: {
      run(address, length) {
        received.push(read(address, Int32Array, length));
        const view = new DataView(exportMemory.buffer);
        view.setInt32(reference + targetLayout.arrayLengthOffset, 2, true);
        view.setUint32(reference + targetLayout.arrayDataPointerOffset, dataAddress, true);
        new Float64Array(exportMemory.buffer, dataAddress, 2).set([0.25, -8]);
        return reference;
      },
    } },
    staging,
  }));

  const result = invoke(Int32Array.of(-1, 70_000));
  assert.ok(result instanceof Float64Array);
  assert.deepEqual([...result], [0.25, -8]);
  assert.throws(() => invoke(Uint32Array.of(1)), /i32\[\] value must be Int32Array, an array, or null/);
  assert.deepEqual([...invoke([-1, 70_000])], [0.25, -8]);
  assert.deepEqual(received, [[-1, 70_000], [-1, 70_000]]);
});

test("passes null strings without acquiring handles and surfaces release failures", () => {
  const handles = createInteropHandleTable();
  const nullString = createManagedInteropExport(request({
    descriptor: descriptor({ parameters: ["string"] }), handles,
    instance: { exports: { run(handle) { assert.equal(handle, 0); return 42; } } },
  }));
  assert.equal(nullString(null), 42);
  assert.equal(handles.count, 0);
  const failure = new Error("handle release failed");
  let released = 0;
  const invoke = createManagedInteropExport(request({
    descriptor: descriptor({ parameters: ["string"] }),
    handles: { acquire: () => 7, release(handle) {
      assert.equal(handle, 7); released++; throw failure;
    } },
  }));
  assert.throws(() => invoke("temporary"), error => error === failure);
  assert.equal(released, 1);
});

// A block staged for an argument the call never reaches managed code with is freed by the host.
test("frees staged arrays when a later argument cannot cross", () => {
  const { staging, freed } = stagingOver(new WebAssembly.Memory({ initial: 1 }));
  let calls = 0;
  const invoke = createManagedInteropExport(request({
    descriptor: descriptor({ parameters: ["bytes", "f64[]", "string"] }),
    instance: { exports: { run() { calls++; return 0; } } },
    staging,
  }));
  assert.throws(() => invoke(Uint8Array.of(1, 2), [], 5), /string value must be a string or null/);
  assert.equal(calls, 0);
  // The byte array's block is freed; the empty array staged none.
  assert.deepEqual(freed, [4096]);
});

// A host built without the runtime's allocator, such as one passing only scalars, refuses a number array.
test("refuses a number array without staging", () => {
  const invoke = createManagedInteropExport(request({
    descriptor: descriptor({ parameters: ["bytes"] }),
    instance: { exports: { run() { return 0; } } },
  }));
  for (const value of [Uint8Array.of(1), null]) assert.throws(() => invoke(value), /does not stage number arrays/);
});

// A staging must stage and discard, as callbacks and status services require too.
test("refuses a staging that cannot stage and discard", () => {
  const discardOnly = { discard() {} };
  const stageOnly = { stage() { return [0, 0]; } };
  for (const staging of [null, 1, discardOnly, stageOnly]) {
    assert.throws(() => createManagedInteropExport(request({ staging })), /number-array staging is invalid/);
  }
});

test("converts low-level WebAssembly exceptions and preserves unrelated failures", () => {
  const tag = new WebAssembly.Tag({ parameters: [] });
  const wasmException = new WebAssembly.Exception(tag, []);
  let cleared = 0;
  const managed = createManagedInteropExport(request({
    instance: { exports: {
      run() { throw wasmException; },
      exception_get_active: () => 1,
      exception_get_active_type_id: () => 42,
      exception_clear_active: () => { cleared++; },
    } },
  }));
  assert.throws(() => managed(), error => error instanceof NetWasmManagedError
    && error.managedType === 42);
  assert.equal(cleared, 1);

  for (const [cause, active] of [[new Error("ordinary"), 1], [wasmException, 0]]) {
    const direct = createManagedInteropExport(request({
      instance: { exports: {
        run() { throw cause; },
        exception_get_active: () => active,
      } },
    }));
    assert.throws(() => direct(), error => error instanceof NetWasmManagedError);
  }
});

test("maps runtime traps through terminal managed-exception events", () => {
  const trap = new WebAssembly.RuntimeError("trap");
  for (const event of [null, { typeId: 73 }]) {
    let active = 1;
    let finalizerFailure = true;
    let cleared = 0;
    const invoke = createManagedInteropExport(request({
      exceptionReporter: reporter(event),
      instance: { exports: {
        run() {
          if (finalizerFailure) throw trap;
          assert.equal(active, 0);
          return 42;
        },
        exception_get_active: () => active,
        exception_clear_active() {
          cleared++;
          active = 0;
          finalizerFailure = false;
        },
      } },
    }));
    assert.throws(() => invoke(), error => event === null
      ? error === trap
      : error instanceof NetWasmManagedError && error.managedType === 73
        && error.cause === trap && active === 0 && !finalizerFailure);
    assert.equal(cleared, event === null ? 0 : 1);
    if (event !== null) {
      assert.equal(invoke(), 42);
      assert.equal(cleared, 1);
    } else {
      assert.equal(active, 1);
      assert.equal(finalizerFailure, true);
    }
  }
});

test("preserves host/managed errors and wraps ordinary sync and async failures", async () => {
  for (const cause of [new NetWasmHostError("host"), new NetWasmManagedError("managed")]) {
    const invoke = createManagedInteropExport(request({
      instance: { exports: { run() { throw cause; }, exception_get_active: () => 0 } },
    }));
    assert.throws(() => invoke(), error => error === cause);
  }
  const ordinary = new Error("ordinary");
  const sync = createManagedInteropExport(request({
    instance: { exports: { run() { throw ordinary; }, exception_get_active: () => 0 } },
  }));
  assert.throws(() => sync(), error => error instanceof NetWasmManagedError
    && error.cause === ordinary);
  const async = createManagedInteropExport(request({
    descriptor: descriptor({ asyncReturn: "task", statusExport: "status", completeExport: "complete" }),
    instance: { exports: { run() { throw ordinary; }, exception_get_active: () => 0 } },
  }));
  await assert.rejects(() => async(), error => error instanceof NetWasmManagedError
    && error.cause === ordinary);
});

test("throws the JavaScript error the export's catch offered in place of the managed failure", () => {
  const offered = new TypeError("offered by JavaScript");
  for (const cause of [new NetWasmHostError("host"), new Error("ordinary")]) {
    const failures = [{ value: offered }];
    const invoke = createManagedInteropExport(request({
      instance: { exports: { run() { throw cause; }, exception_get_active: () => 0 } },
      takeExportFailure: () => failures.shift() ?? null,
    }));
    assert.throws(() => invoke(), error => error === offered);
    // Once taken, the offer is gone: the next failure is the export's own.
    assert.throws(() => invoke(), error => error === cause || error.cause === cause);
  }
});

test("observes every managed async completion state and completes once", async () => {
  for (const state of ["success", "void", "cancelled", "failed", "trap", "ordinary"]) {
    let polls = 0;
    let completed = 0;
    const exports = {
      run: () => 5,
      status() {
        polls++;
        if (polls === 1) return 0;
        if (state === "trap") throw new WebAssembly.RuntimeError("trap");
        if (state === "ordinary") throw new Error("ordinary");
        return state === "success" || state === "void" ? 1 : state === "cancelled" ? 3 : 2;
      },
      result: () => 37,
      complete(handle) { assert.equal(handle, 5); completed++; return 0; },
    };
    const invoke = createManagedInteropExport(request({
      descriptor: descriptor({
        asyncReturn: "task", statusExport: "status", completeExport: "complete", completionResult: "exception-handle-v1",
        resultExport: "result", result: state === "void" ? "void" : "i32",
      }),
      instance: { exports },
    }));
    const promise = invoke();
    if (state === "success") assert.equal(await promise, 37);
    else if (state === "void") assert.equal(await promise, undefined);
    else if (state === "cancelled") {
      await assert.rejects(() => promise, error => error.name === "AbortError");
    } else if (state === "failed") {
      await assert.rejects(() => promise, NetWasmManagedError);
    } else if (state === "trap") {
      await assert.rejects(() => promise, WebAssembly.RuntimeError);
    } else {
      await assert.rejects(() => promise, NetWasmManagedError);
    }
    assert.equal(completed, 1);
  }
});

test("rejects malformed managed-export composition", () => {
  const valid = request();
  for (const value of [
    null, [], {}, { ...valid, extra: true }, { ...valid, [Symbol("invalid")]: true },
    Object.defineProperty({ ...valid }, "descriptor", {
      enumerable: true, get: () => valid.descriptor,
    }),
  ]) assert.throws(() => createManagedInteropExport(value), TypeError);
  for (const descriptorValue of [null, [], {}, { name: "run", parameters: null }]) {
    assert.throws(() => createManagedInteropExport({
      ...valid, descriptor: descriptorValue,
    }), /descriptor/);
  }
  for (const instance of [null, [], {}, { exports: null }]) {
    assert.throws(() => createManagedInteropExport({ ...valid, instance }), /instance/);
  }
  for (const exceptionReporter of [null, {}, { consumeTerminalEvent: null }]) {
    assert.throws(() => createManagedInteropExport({
      ...valid, exceptionReporter,
    }), /reporter/);
  }
  for (const key of ["assertAvailable", "observeAsyncExport"]) {
    assert.throws(() => createManagedInteropExport({ ...valid, [key]: null }), /lifetime actions/);
  }
  for (const services of [
    { getMemory: null }, { handles: null }, { handles: 1 },
    { handles: {} }, { handles: { acquire() {}, release: null } },
  ]) {
    assert.throws(() => createManagedInteropExport({ ...valid, ...services }), /memory services/);
  }
  assert.throws(() => createManagedInteropExport(request({
    descriptor: descriptor({ asyncReturn: "task" }), consumeExceptionPayload: null,
  })), /payload consumer/);
});

test("delegates async observation through the injected lifetime capability", async () => {
  let checked = 0;
  let completed = 0;
  const invoke = createManagedInteropExport(request({
    descriptor: descriptor({
      asyncReturn: "task", statusExport: "status", resultExport: "result", completeExport: "complete", completionResult: "exception-handle-v1",
    }),
    instance: { exports: {
      run: () => 5, status: handle => { assert.equal(handle, 5); return 1; },
      result: handle => { assert.equal(handle, 5); return 42; },
      complete: handle => { assert.equal(handle, 5); completed++; return 0; },
    } },
    assertAvailable() { checked++; },
    observeAsyncExport(operation) {
      assert.equal(operation.name, "run");
      assert.equal(operation.readStatus(), 1);
      const result = operation.readResult();
      operation.complete();
      return Promise.resolve(result);
    },
  }));
  assert.equal(await invoke(), 42);
  assert.equal(checked, 1);
  assert.equal(completed, 1);
});

test("passes async string arguments as handles released with the start and stages typed arrays", async () => {
  const handles = createInteropHandleTable();
  const values = Float32Array.of(0.5, 2);
  const stagingMemory = new WebAssembly.Memory({ initial: 1 });
  const { staging, read } = stagingOver(stagingMemory);
  const invoke = createManagedInteropExport(request({
    descriptor: descriptor({
      parameters: ["string", "f32[]", "bytes"], result: "void",
      asyncReturn: "task", statusExport: "status", completeExport: "complete", completionResult: "exception-handle-v1",
    }),
    handles,
    instance: { exports: {
      run(name, arrayAddress, arrayLength, emptyAddress, emptyLength) {
        assert.equal(handles.get(name), "title");
        assert.deepEqual(read(arrayAddress, Float32Array, arrayLength), [0.5, 2]);
        assert.deepEqual([emptyAddress, emptyLength], [0, -1]);
        return 9;
      },
      status: () => 1,
      complete: () => 0,
    } },
    staging,
    observeAsyncExport(operation) {
      // The start has already copied the arguments; the string's handle ends with it.
      assert.equal(handles.count, 1);
      assert.equal(operation.readResult(), undefined);
      return Promise.resolve();
    },
  }));
  assert.equal(await invoke("title", values, null), undefined);
  assert.equal(handles.count, 0);
});

// Issue #127: the completed task's string, array or JSObject result is read as a
// synchronous export's result is.
test("lifts async string, typed array and JSObject results from the completed task", async () => {
  const exportMemory = new WebAssembly.Memory({ initial: 1 });
  const view = new DataView(exportMemory.buffer);
  const text = 1024;
  view.setInt32(text + targetLayout.stringLengthOffset, 2, true);
  view.setUint16(text + targetLayout.stringDataOffset, "o".charCodeAt(0), true);
  view.setUint16(text + targetLayout.stringDataOffset + 2, "k".charCodeAt(0), true);
  const doubles = 2048;
  const data = 2112;
  view.setInt32(doubles + targetLayout.arrayLengthOffset, 2, true);
  view.setInt32(doubles + targetLayout.arrayDataPointerOffset, data, true);
  view.setFloat64(data, 1.5, true);
  view.setFloat64(data + 8, -2, true);
  const handles = createInteropHandleTable();
  const page = { id: "page" };
  const pageHandle = handles.acquire(page);
  const run = (result, value) => createManagedInteropExport(request({
    descriptor: descriptor({
      result, asyncReturn: "task", statusExport: "status", resultExport: "result",
      completeExport: "complete", completionResult: "exception-handle-v1",
    }),
    getMemory: () => exportMemory,
    handles,
    instance: { exports: { run: () => 3, status: () => 1, result: () => value, complete: () => 0 } },
    observeAsyncExport(operation) { return Promise.resolve(operation.readResult()); },
  }))();
  assert.equal(await run("string", text), "ok");
  assert.deepEqual(await run("f64[]", doubles), Float64Array.of(1.5, -2));
  assert.strictEqual(await run("object", pageHandle), page);
  assert.equal(await run("object", 0), null);
  assert.equal(await run("string", 0), null);
});

// Issue #126: an async export call takes { signal }, as a worker call does. The
// caller stops waiting; the managed call runs on and is still observed.
test("abandons an async export call when its signal aborts", async () => {
  let finish;
  let completed = 0;
  let started = 0;
  const asyncExport = descriptor({
    parameters: ["i32"], asyncReturn: "task", statusExport: "status", resultExport: "result",
    completeExport: "complete", completionResult: "exception-handle-v1",
  });
  const invoke = createManagedInteropExport(request({
    descriptor: asyncExport,
    instance: { exports: {
      run: () => { started++; return 4; }, status: () => 1, result: () => 9, complete: () => 0,
    } },
    observeAsyncExport(operation) {
      return new Promise((resolve, reject) => {
        finish = failure => {
          completed++;
          if (failure) reject(failure);
          else resolve(operation.readResult());
        };
      });
    },
  }));
  const controller = new AbortController();
  const abandoned = invoke(1, { signal: controller.signal });
  controller.abort(new Error("caller stopped"));
  await assert.rejects(abandoned, /caller stopped/);
  finish();
  assert.equal(completed, 1);

  const plain = invoke(2, {});
  finish();
  assert.equal(await plain, 9);
  const kept = new AbortController();
  const rejected = invoke(3, { signal: kept.signal });
  finish(new Error("managed failure"));
  await assert.rejects(rejected, /managed failure/);
  kept.abort();

  assert.equal(started, 3);
  await assert.rejects(invoke(4, { signal: AbortSignal.abort(new Error("already")) }), /already/);
  assert.equal(started, 3);
  for (const options of [null, 1, [], { extra: true }, { signal: {} }, { [Symbol("s")]: true },
    Object.defineProperty({}, "signal", { enumerable: true, get: () => null })]) {
    assert.throws(() => invoke(5, options), TypeError);
  }
  // A synchronous export takes no options.
  const sync = createManagedInteropExport(request({ descriptor: descriptor({ parameters: ["i32"] }) }));
  assert.throws(() => sync(1, {}), /invalid argument count/);
});

test("transfers JSObject arguments to the managed wrapper and looks up JSObject results", () => {
  const handles = createInteropHandleTable();
  const element = { id: "element" };
  const callback = () => {};
  let received;
  const invoke = createManagedInteropExport(request({
    descriptor: descriptor({ parameters: ["object", "object", "string"], result: "object" }),
    handles,
    instance: { exports: { run(first, second, absent) {
      received = [handles.get(first), handles.get(second), absent];
      return first;
    } } },
  }));
  assert.strictEqual(invoke(element, callback, null), element);
  assert.deepEqual(received, [element, callback, 0]);
  // The wrappers own both handles; neither is released by the call.
  assert.equal(handles.count, 2);

  const empty = createManagedInteropExport(request({
    descriptor: descriptor({ parameters: ["object"], result: "object" }),
    instance: { exports: { run: handle => handle } },
  }));
  assert.equal(empty(null), null);
});

test("releases JSObject argument handles when a later argument is invalid", () => {
  const handles = createInteropHandleTable();
  const invoke = createManagedInteropExport(request({
    descriptor: descriptor({ parameters: ["object", "object"], result: "void" }),
    handles,
    instance: { exports: { run() { assert.fail("must not run"); } } },
  }));
  assert.throws(() => invoke({}, 1), /JSObject value must be an object, function, or null/);
  assert.equal(handles.count, 0);
});

test("enters the shared export depth guard for the whole call", () => {
  const events = [];
  const invoke = createManagedInteropExport(request({
    instance: { exports: { run() { events.push("run"); return 7; } } },
    enterExport() {
      events.push("enter");
      return () => events.push("leave");
    },
  }));
  assert.equal(invoke(), 7);
  assert.deepEqual(events, ["enter", "run", "leave"]);

  const refused = createManagedInteropExport(request({
    instance: { exports: { run() { assert.fail("must not run"); } } },
    enterExport() { throw new NetWasmHostError("too deep"); },
  }));
  assert.throws(() => refused(), /too deep/);
  assert.throws(() => createManagedInteropExport(request({ enterExport: 1 })), /lifetime actions/);
});

// A nullable crosses as its presence and value, a nullable result as the record
// its returned address names; a handle value's receiver releases the handle.
test("crosses nullable and handle values through a managed export", () => {
  const handles = createInteropHandleTable();
  const view = new DataView(memory.buffer);
  let received;
  const nullable = createManagedInteropExport(request({
    descriptor: descriptor({ parameters: ["i32?", "date?", "any"], result: "f64?" }),
    handles,
    instance: { exports: { run: (...values) => {
      received = values;
      view.setInt32(256, values[0], true);
      view.setFloat64(264, 2.5, true);
      return 256;
    } } },
  }));
  assert.equal(nullable(7, null, "text"), 2.5);
  assert.deepEqual(received.slice(0, 4), [1, 7, 0, -62_135_596_800_000]);
  assert.equal(handles.count, 0);
  assert.equal(nullable(undefined, new Date(5), null), null);
  assert.deepEqual(received, [0, 0, 1, 5, 0]);

  const value = { key: 1 };
  const result = createManagedInteropExport(request({
    descriptor: descriptor({ parameters: [], result: "any" }),
    handles,
    instance: { exports: { run: () => handles.acquire(value) } },
  }));
  assert.equal(result(), value);
  assert.equal(handles.count, 0);
  const none = createManagedInteropExport(request({
    descriptor: descriptor({ parameters: ["string[]"], result: "error" }),
    handles,
    instance: { exports: { run: () => 0 } },
  }));
  assert.equal(none(["a", null]), null);
  assert.throws(() => none([1]), NetWasmHostError);
});