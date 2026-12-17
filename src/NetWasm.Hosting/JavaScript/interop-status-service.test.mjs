// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";

import { createInteropHandleTable } from "./interop-handle-table.mjs";
import { createInteropStatusService } from "./interop-status-service.mjs";
import { createJavaScriptErrorChannel } from "./javascript-error-channel.mjs";
import { writeManagedInteropString } from "./managed-interop-memory-codec.mjs";
import { createValueArrayStaging } from "./value-array-staging.mjs";
import { createManagedInteropExport } from "./managed-interop-export.mjs";
import { NetWasmHostError } from "./managed-errors.mjs";

const layout = Object.freeze({
  stringLengthOffset: 4,
  stringDataOffset: 8,
  arrayLengthOffset: 4,
  arrayDataPointerOffset: 8,
  spanReferenceOffset: 0,
  spanLengthOffset: 4,
});
const statusAbi = Object.freeze({
  successStatus: 0,
  hostFailureStatus: 1,
  scalarResultOffset: 0,
});
const baseDescriptor = Object.freeze({ call: "status",
  module: "example:app/interop@1.0.0",
  name: "service",
  parameters: Object.freeze([]),
  result: "void",
});

function descriptor(overrides = {}) {
  return { ...baseDescriptor, ...overrides };
}

// The runtime's allocator over a request's memory: blocks from a bump pointer, every freed block recorded.
function stagingFor(getMemory, start = 4096) {
  let next = start;
  const freed = [];
  const runtime = {
    native_alloc(size) { const address = next; next += size; return address; },
    native_free(address) { freed.push(address); },
  };
  const staging = createValueArrayStaging({
    getInstance: () => ({ exports: runtime }), getMemory, runtimeModules: {}, target: "wasm32",
  });
  return { staging, freed };
}

// A staged number array: its block's address and length, the elements as the given typed array.
function stagedArray(memory, address, length, constructor) {
  return length < 0 ? null
    : [...new constructor(memory.buffer.slice(address, address + length * constructor.BYTES_PER_ELEMENT))];
}

// A number array result written to the result descriptor: the block's address, then the length 8 bytes after it.
function stagedResult(memory, constructor) {
  const view = new DataView(memory.buffer);
  return stagedArray(memory, view.getUint32(0, true), view.getInt32(8, true), constructor);
}

function request(overrides = {}) {
  const memory = new WebAssembly.Memory({ initial: 1 });
  const getMemory = overrides.getMemory ?? (() => memory);
  return {
    staging: stagingFor(getMemory).staging,
    assertAsyncDeliveryAvailable() {},
    callbacks: [],
    descriptor: descriptor(),
    errors: { captureThrow() {}, captureRejection() {}, discardPending() {} },
    exceptionReporter: { consumeTerminalEvent: () => null },
    getInstance: () => ({ exports: {} }),
    getMemory: () => memory,
    handles: createInteropHandleTable(),
    isClosed: () => false,
    observeAsyncFailure() {},
    pendingAsyncOperations: new Map(),
    service() {},
    statusAbi,
    target: "wasm32",
    targetLayout: layout,
    ...overrides,
  };
}

const tick = () => new Promise(resolve => setImmediate(resolve));

test("notifies process observation after an externally invoked subscription callback", async () => {
  let callback;
  const observations = [];
  const handles = createInteropHandleTable();
  const state = request({
    handles,
    callbacks: [{
      module: baseDescriptor.module, importName: baseDescriptor.name,
      parameterIndex: 0, exportName: "callback", parameters: ["bytes"], result: "i32",
    }],
    descriptor: descriptor({ parameters: ["callback"], result: "subscription" }),
    getInstance: () => ({ exports: {
      callback(handle, address, length) {
        assert.equal(handle, 7);
        assert.deepEqual(stagedArray(state.getMemory(), address, length, Uint8Array), [21]);
        return 42;
      },
    } }),
    service(value) { callback = value; return { dispose() {} }; },
  });
  const invoke = createInteropStatusService(state, error => observations.push({ error, handles: handles.count }));
  assert.equal(invoke(7, 0), 0);
  assert.deepEqual(observations, []);
  assert.equal(callback(new Uint8Array([21])), 42);
  assert.deepEqual(observations, []);
  await tick();
  assert.deepEqual(observations, [{ error: undefined, handles: 1 }]);
});

// A callback passed to an import that returns no JSSubscription belongs to JavaScript: the host keeps its handle until
// JavaScript collects the function, and releases every callback handle of a failed import, read or not.
test("keeps the callbacks of a successful import and releases those of a failed one", async () => {
  const original = globalThis.FinalizationRegistry;
  const registered = [];
  globalThis.FinalizationRegistry = class {
    register(target, held) { registered.push({ target, held }); }
  };
  try {
    const callbacks = [0, 2].map(parameterIndex => ({
      module: baseDescriptor.module, importName: baseDescriptor.name,
      parameterIndex, exportName: "callback", parameters: [], result: "i32",
    }));
    for (const asyncReturn of [null, "task"]) {
      const released = [];
      let kept;
      let fail = false;
      const asyncDescriptor = asyncReturn === null ? {} : {
        asyncReturn, resolveExport: "resolve", rejectExport: "reject", cancelExport: "cancel",
      };
      const invoke = createInteropStatusService(request({
        callbacks,
        descriptor: descriptor({ parameters: ["callback", "i32?", "callback"], result: "i32", ...asyncDescriptor }),
        getInstance: () => ({ exports: {
          callback: handle => handle * 10,
          handle_release: handle => released.push(handle),
          resolve() {}, reject() {}, cancel() {},
        } }),
        service(first, value, second) {
          kept = [first, second];
          if (fail) throw new Error("refused");
          return 1;
        },
      }));
      const call = (...values) => asyncReturn === null ? invoke(...values, 0) : invoke(...values, 5, 0);

      registered.length = 0;
      assert.equal(call(7, 1, 3, 8), 0);
      assert.deepEqual(registered.map(entry => entry.held), [7, 8]);
      assert.deepEqual(kept.map(callback => callback()), [70, 80]);
      assert.deepEqual(registered.map(entry => entry.target), kept);
      assert.deepEqual(released, []);

      // A null delegate crosses as handle 0 and has nothing to release.
      registered.length = 0;
      assert.equal(call(0, 0, 0, 9), 0);
      assert.equal(kept[0], null);
      assert.deepEqual(registered.map(entry => entry.held), [9]);

      fail = true;
      registered.length = 0;
      assert.equal(call(7, 1, 3, 8), 1);
      assert.deepEqual(released, [7, 8]);
      assert.deepEqual(registered, []);
      assert.throws(() => kept[0](), /released when the import that passed it failed/);
    }

    // An argument that fails to convert before the second callback is read still releases both.
    const released = [];
    const invoke = createInteropStatusService(request({
      callbacks,
      descriptor: descriptor({ parameters: ["callback", "string", "callback"], result: "i32" }),
      getInstance: () => ({ exports: { callback() {}, handle_release: handle => released.push(handle) } }),
      service() { return 1; },
    }));
    assert.equal(invoke(7, 0x7fff_fff0, 8, 0), 1);
    assert.deepEqual(released, [7, 8]);
  } finally {
    globalThis.FinalizationRegistry = original;
  }
});

test("defers reentrant callback observation until the host service returns", async () => {
  const events = [];
  const invoke = createInteropStatusService(request({
    callbacks: [{
      module: baseDescriptor.module, importName: baseDescriptor.name,
      parameterIndex: 0, exportName: "callback", parameters: [], result: "void",
    }],
    descriptor: descriptor({ parameters: ["callback"] }),
    getInstance: () => ({ exports: { callback() { events.push("callback"); } } }),
    service(callback) { callback(); events.push("service-return"); },
  }), () => { events.push("observe"); throw new Error("observer failure"); });
  assert.equal(invoke(7, 0), 0);
  events.push("guest-return");
  assert.deepEqual(events, ["callback", "service-return", "guest-return"]);
  await tick();
  assert.deepEqual(events, ["callback", "service-return", "guest-return", "observe"]);
});

test("preserves callback failures while notifying the process after cleanup", async () => {
  for (const cause of [new WebAssembly.RuntimeError("trap"), new Error("foreign"), undefined]) {
    let callback;
    const observations = [];
    const handles = createInteropHandleTable();
    const state = request({
      handles,
      callbacks: [{
        module: baseDescriptor.module, importName: baseDescriptor.name,
        parameterIndex: 0, exportName: "callback", parameters: ["bytes"], result: "void",
      }],
      descriptor: descriptor({ parameters: ["callback"] }),
      getInstance: () => ({ exports: { callback() { throw cause; } } }),
      service(value) { callback = value; },
    });
    assert.equal(createInteropStatusService(state, error => observations.push(error))(7, 0), 0);
    let failure;
    assert.throws(() => callback(new Uint8Array([21])), error => { failure = error; return true; });
    assert.equal(handles.count, 0);
    assert.deepEqual(observations, []);
    await tick();
    assert.deepEqual(observations, [failure]);
  }
});

test("lifts a span argument as a view whose writes reach the guest", () => {
  const memory = new WebAssembly.Memory({ initial: 1 });
  const view = new DataView(memory.buffer);
  view.setUint32(32 + layout.spanReferenceOffset, 128, true);
  view.setInt32(32 + layout.spanLengthOffset, 3, true);
  new Uint8Array(memory.buffer, 128, 3).set([1, 2, 3]);
  const invoke = createInteropStatusService(request({
    descriptor: descriptor({ parameters: ["u8-view", "i32"], result: "i32" }),
    getMemory: () => memory,
    service(pixels, scalar) {
      assert.ok(pixels instanceof Uint8Array);
      assert.equal(pixels.buffer, memory.buffer);
      assert.deepEqual([...pixels], [1, 2, 3]);
      pixels.fill(scalar);
      return pixels.length;
    },
  }));
  assert.equal(invoke(32, 7, 0), 0);
  assert.deepEqual([...new Uint8Array(memory.buffer, 128, 3)], [7, 7, 7]);
  assert.equal(new DataView(memory.buffer).getInt32(0, true), 3);
});

test("lifts every host-service argument family and writes a scalar result", () => {
  const memory = new WebAssembly.Memory({ initial: 1 });
  const view = new DataView(memory.buffer);
  view.setInt32(32 + layout.stringLengthOffset, 4, true);
  writeManagedInteropString({
    memory, reference: 32, target: "wasm32", targetLayout: layout, value: "text",
  });
  view.setInt32(64 + layout.arrayLengthOffset, 3, true);
  view.setUint32(64 + layout.arrayDataPointerOffset, 128, true);
  new Uint8Array(memory.buffer, 128, 3).set([1, 2, 3]);
  const handles = createInteropHandleTable();
  const object = {};
  const subscription = { dispose() {} };
  const objectHandle = handles.acquire(object);
  const subscriptionHandle = handles.acquire(subscription);
  const callbacks = [{
    module: baseDescriptor.module,
    importName: baseDescriptor.name,
    parameterIndex: 4,
    exportName: "callback_1",
    parameters: ["i32"],
    result: "i32",
  }];
  const invoke = createInteropStatusService(request({
    callbacks,
    descriptor: descriptor({
      parameters: ["string", "bytes", "object", "subscription", "callback", "i32"],
      result: "i32",
    }),
    getInstance: () => ({ exports: { callback_1: (handle, value) => handle + value } }),
    getMemory: () => memory,
    handles,
    service(string, bytes, objectValue, subscriptionValue, callback, scalar) {
      assert.equal(string, "text");
      assert.deepEqual([...bytes], [1, 2, 3]);
      assert.equal(objectValue, object);
      assert.equal(subscriptionValue, subscription);
      assert.equal(callback(5), 14);
      assert.equal(scalar, 41);
      return 42;
    },
  }));
  assert.equal(Object.isFrozen(invoke), true);
  assert.equal(invoke(32, 64, objectHandle, subscriptionHandle, 9, 41, 0), 0);
  assert.equal(view.getInt32(0, true), 42);

  const nulls = createInteropStatusService(request({
    callbacks,
    descriptor: descriptor({
      parameters: ["string", "bytes", "object", "subscription", "callback"],
    }),
    service(...values) { assert.deepEqual(values, [null, null, null, null, null]); },
  }));
  assert.equal(nulls(0, 0, 0, 0, 0, 0), 0);
});

test("lifts typed array arguments with their element type", () => {
  const memory = new WebAssembly.Memory({ initial: 1 });
  const view = new DataView(memory.buffer);
  view.setInt32(64 + layout.arrayLengthOffset, 2, true);
  view.setUint32(64 + layout.arrayDataPointerOffset, 128, true);
  new Uint16Array(memory.buffer, 128, 2).set([65_535, 7]);
  const invoke = createInteropStatusService(request({
    descriptor: descriptor({ parameters: ["u16[]"] }),
    getMemory: () => memory,
    service(values) {
      assert.ok(values instanceof Uint16Array);
      assert.deepEqual([...values], [65_535, 7]);
    },
  }));
  assert.equal(invoke(64, 0), 0);
});

// Results go through one view per memory buffer; growing memory replaces the buffer, and the next result is written
// to the new one.
test("writes a result to the new buffer after memory grows", () => {
  const state = request({ descriptor: descriptor({ result: "string" }), service: () => "value" });
  const invoke = createInteropStatusService(state);
  assert.equal(invoke(0), 0);
  const first = new DataView(state.getMemory().buffer).getInt32(0, true);
  assert.equal(state.handles.get(first), "value");
  state.getMemory().grow(1);
  assert.equal(invoke(16), 0);
  const second = new DataView(state.getMemory().buffer).getInt32(16, true);
  assert.notEqual(second, 0);
  assert.equal(state.handles.get(second), "value");
});

// Two instances, two memories: the view one result used is never used to write the other's.
test("writes each instance's results to its own memory", () => {
  const first = request({ descriptor: descriptor({ result: "string" }), service: () => "first" });
  const second = request({ descriptor: descriptor({ result: "object" }), service: () => ({ second: true }) });
  const invokeFirst = createInteropStatusService(first);
  const invokeSecond = createInteropStatusService(second);
  for (let round = 0; round < 3; round++) {
    assert.equal(invokeFirst(round * 8), 0);
    assert.equal(invokeSecond(round * 8 + 4), 0);
  }
  for (let round = 0; round < 3; round++) {
    const firstView = new DataView(first.getMemory().buffer);
    const secondView = new DataView(second.getMemory().buffer);
    assert.equal(first.handles.get(firstView.getInt32(round * 8, true)), "first");
    assert.equal(firstView.getInt32(round * 8 + 4, true), 0);
    assert.deepEqual(second.handles.get(secondView.getInt32(round * 8 + 4, true)), { second: true });
    assert.equal(secondView.getInt32(round * 8, true), 0);
  }
});

test("writes every reference-shaped host-service result", () => {
  const cases = [
    ["string", "value", value => assert.equal(value, "value")],
    ["string", null, value => assert.equal(value, null)],
    ["bytes", new Uint8Array([1, 2]), value => assert.deepEqual([...value], [1, 2])],
    ["bytes", null, value => assert.equal(value, null)],
    ["i64[]", BigInt64Array.of(-1n, 2n), value => assert.deepEqual([...value], [-1n, 2n])],
    ["f32[]", null, value => assert.equal(value, null)],
    ["object", { key: 1 }, value => assert.deepEqual(value, { key: 1 })],
    ["object", () => 1, value => assert.equal(value(), 1)],
    ["object", null, value => assert.equal(value, null)],
  ];
  for (const [result, value, assertValue] of cases) {
    const state = request({ descriptor: descriptor({ result }), service: () => value });
    const invoke = createInteropStatusService(state);
    assert.equal(invoke(0), 0);
    if (result === "bytes" || result === "i64[]" || result === "f32[]") {
      // A number array is staged: the block's address at the result, its length (-1 for null) 8 bytes after.
      const constructor = { bytes: Uint8Array, "i64[]": BigInt64Array, "f32[]": Float32Array }[result];
      assertValue(stagedResult(state.getMemory(), constructor));
      assert.equal(state.handles.count, 0);
      continue;
    }
    const handle = new DataView(state.getMemory().buffer).getInt32(0, true);
    if (value === null) assert.equal(handle, 0);
    else assertValue(state.handles.get(handle));
  }

  const calls = [];
  const subscription = { dispose() { calls.push("dispose"); } };
  const state = request({
    descriptor: descriptor({ result: "subscription" }),
    service: () => subscription,
  });
  assert.equal(createInteropStatusService(state)(0), 0);
  const handle = new DataView(state.getMemory().buffer).getInt32(0, true);
  assert.equal(state.handles.get(handle), subscription);
  state.handles.releaseSubscription(handle);
  assert.deepEqual(calls, ["dispose"]);
});

test("maps invalid synchronous service values and invocations to host failure", () => {
  const cases = [
    ["i32", "not an integer"], ["string", 1], ["bytes", "text"], ["u16[]", Int16Array.of(1)],
    ["object", 1],
    ["subscription", {}], ["promise", {}], ["unknown", null],
  ];
  for (const [result, value] of cases) {
    const state = request({ descriptor: descriptor({ result }), service: () => value });
    assert.equal(createInteropStatusService(state)(0), 1);
  }
  const failure = request({ service() { throw new Error("private"); } });
  assert.equal(createInteropStatusService(failure)(0), 1);
});

test("settles Promise-style callback services and owns callback releases", async () => {
  for (const rejected of [false, true]) {
    const calls = [];
    const observations = [];
    const state = request({
      callbacks: [0, 1].map((parameterIndex) => ({
        module: baseDescriptor.module,
        importName: baseDescriptor.name,
        parameterIndex,
        exportName: parameterIndex === 0 ? "success" : "failure",
        parameters: parameterIndex === 0 ? ["i32"] : [],
        result: "void",
      })),
      descriptor: descriptor({ parameters: ["callback", "callback"], result: "promise" }),
      getInstance: () => ({ exports: {
        success: (handle, value) => calls.push(["success", handle, value]),
        failure: handle => calls.push(["failure", handle]),
        handle_release: handle => calls.push(["release", handle]),
      } }),
      service: () => rejected ? Promise.reject(new Error("rejected")) : Promise.resolve(37),
    });
    assert.equal(createInteropStatusService(state, error => observations.push(error))(7, 8, 0), 0);
    const handle = new DataView(state.getMemory().buffer).getInt32(0, true);
    await tick();
    assert.deepEqual(calls[0], rejected ? ["failure", 8] : ["success", 7, 37]);
    assert.deepEqual(observations, [undefined]);
    state.handles.releaseSubscription(handle);
    assert.deepEqual(calls.slice(1), [["release", 7], ["release", 8]]);
  }

  const invalid = request({
    callbacks: [{
      module: baseDescriptor.module, importName: baseDescriptor.name,
      parameterIndex: 0, exportName: "success", parameters: [], result: "void",
    }],
    descriptor: descriptor({ parameters: ["callback"], result: "promise" }),
  });
  assert.equal(createInteropStatusService(invalid)(7, 0), 1);
});

test("suppresses Promise-style callbacks after subscription disposal", async () => {
  for (const rejected of [false, true]) {
    let settle;
    const calls = [];
    const state = request({
      callbacks: [0, 1].map(parameterIndex => ({
        module: baseDescriptor.module, importName: baseDescriptor.name, parameterIndex,
        exportName: parameterIndex === 0 ? "success" : "failure",
        parameters: parameterIndex === 0 ? ["i32"] : [], result: "void",
      })),
      descriptor: descriptor({ parameters: ["callback", "callback"], result: "promise" }),
      getInstance: () => ({ exports: {
        success: () => calls.push("success"), failure: () => calls.push("failure"),
        handle_release: () => {},
      } }),
      service: () => new Promise((resolve, reject) => {
        settle = rejected ? () => reject(new Error("failure")) : () => resolve(1);
      }),
    });
    createInteropStatusService(state)(7, 8, 0);
    const handle = new DataView(state.getMemory().buffer).getInt32(0, true);
    state.handles.releaseSubscription(handle);
    settle();
    await tick();
    assert.deepEqual(calls, []);
  }
});

test("contains Promise-style managed callback failures", async () => {
  for (const rejected of [false, true]) {
    const failures = [];
    const state = request({
      callbacks: [0, 1].map(parameterIndex => ({
        module: baseDescriptor.module, importName: baseDescriptor.name, parameterIndex,
        exportName: parameterIndex === 0 ? "success" : "failure",
        parameters: parameterIndex === 0 ? ["i32"] : [], result: "void",
      })),
      descriptor: descriptor({ parameters: ["callback", "callback"], result: "promise" }),
      getInstance: () => ({ exports: {
        success() { throw new Error("success failed"); },
        failure() { throw new Error("failure failed"); },
        handle_release() {},
      } }),
      observeAsyncFailure: cause => failures.push(cause),
      service: () => rejected ? Promise.reject(new Error("service failed")) : Promise.resolve(37),
    });
    assert.equal(createInteropStatusService(state)(7, 8, 0), 0);
    await tick();
    assert.equal(failures.length, 1);
    assert.match(failures[0].message, rejected ? /failure/ : /success/);
  }
});

test("settles and cancels task-style asynchronous services", async () => {
  for (const mode of ["scalar", "void", "invalid", "rejected"]) {
    const calls = [];
    const state = request({
      descriptor: descriptor({
        asyncReturn: "task",
        resolveExport: "resolve",
        rejectExport: "reject",
        cancelExport: "cancel",
        result: mode === "void" ? "void" : "i32",
      }),
      getInstance: () => ({ exports: {
        resolve: (...values) => calls.push(["resolve", ...values]),
        reject: (...values) => calls.push(["reject", ...values]),
        cancel: (...values) => calls.push(["cancel", ...values]),
      } }),
      service: () => mode === "rejected" ? Promise.reject(new Error("failure"))
        : Promise.resolve(mode === "invalid" ? "bad" : 37),
    });
    assert.equal(createInteropStatusService(state)(5, 0), 0);
    assert.equal(state.pendingAsyncOperations.has(5), true);
    await tick();
    assert.equal(state.pendingAsyncOperations.size, 0);
    assert.deepEqual(calls, mode === "scalar" ? [["resolve", 5, 37]]
      : mode === "void" ? [["resolve", 5]] : [["reject", 5]]);
  }

  for (const rejected of [false, true]) {
    let settle;
    const calls = [];
    const state = request({
      descriptor: descriptor({
        asyncReturn: "task", resolveExport: "resolve", rejectExport: "reject",
        cancelExport: "cancel", result: "i32",
      }),
      getInstance: () => ({ exports: {
        resolve: () => calls.push("resolve"), reject: () => calls.push("reject"),
        cancel: handle => calls.push(["cancel", handle]),
      } }),
      service: () => new Promise((resolve, reject) => {
        settle = rejected ? () => reject(new Error("failure")) : () => resolve(1);
      }),
    });
    createInteropStatusService(state)(9, 0);
    const operation = state.pendingAsyncOperations.get(9);
    operation.cancel();
    operation.cancel();
    settle();
    await tick();
    assert.deepEqual(calls, [["cancel", 9]]);
  }
});

// An awaited import resumes inside its Promise's reaction, before control returns to the event loop: the module
// receives the result, and its event loop runs what that queued, before a reaction JavaScript adds to the same
// Promise afterwards. .NET's browser runtime resumes from a later timer instead.
test("delivers a task-style result and observes it inside the Promise's own reaction", async () => {
  const order = [];
  let settle;
  const promise = new Promise(resolve => { settle = resolve; });
  const state = request({
    descriptor: descriptor({
      asyncReturn: "task", resolveExport: "resolve", rejectExport: "reject",
      cancelExport: "cancel", result: "i32",
    }),
    getInstance: () => ({ exports: {
      resolve: (handle, value) => order.push(`resolve ${handle} ${value}`),
      reject: () => order.push("reject"),
      cancel: () => order.push("cancel"),
    } }),
    service: () => promise,
  });
  createInteropStatusService(state, failure => order.push(`observed ${failure}`))(4, 0);
  promise.then(() => order.push("later reaction"));
  settle(8);
  await promise;
  assert.deepEqual(order, ["resolve 4 8", "observed undefined", "later reaction"]);
});

// As .NET's browser runtime reads them: undefined is null, and a plain array of numbers is copied into the result's
// typed array, synchronously and when a task settles.
test("reads undefined as null and copies plain arrays into array results", async () => {
  for (const result of ["string", "object", "bytes", "i32[]"]) {
    const state = request({ descriptor: descriptor({ result }), service: () => undefined });
    assert.equal(createInteropStatusService(state)(0), 0, result);
    assert.equal(new DataView(state.getMemory().buffer).getUint32(0, true), 0, result);
    if (result === "bytes" || result === "i32[]") {
      assert.equal(new DataView(state.getMemory().buffer).getInt32(8, true), -1, result);
    }
    assert.equal(state.handles.count, 0, result);
  }
  const copied = request({ descriptor: descriptor({ result: "i32[]" }), service: () => [3, -4] });
  assert.equal(createInteropStatusService(copied)(0), 0);
  assert.deepEqual(stagedResult(copied.getMemory(), Int32Array), [3, -4]);

  for (const [result, value, expected] of [["string", undefined, null], ["f64[]", [1.5, 2], [1.5, 2]]]) {
    const settled = createInteropHandleTable();
    const calls = [];
    const state = request({
      descriptor: descriptor({
        asyncReturn: "task", resolveExport: "resolve", rejectExport: "reject", cancelExport: "cancel", result,
      }),
      handles: settled,
      getInstance: () => ({ exports: {
        // A string resolves through a handle; a number array as its staged block and length.
        resolve(asyncHandle, ...value) {
          calls.push(result === "string"
            ? (value[0] === 0 ? null : settled.get(value[0]))
            : stagedArray(state.getMemory(), value[0], value[1], Float64Array));
        },
        reject: () => calls.push("reject"),
        cancel() {},
      } }),
      service: () => Promise.resolve(value),
    });
    assert.equal(createInteropStatusService(state)(5, 0), 0);
    await tick();
    assert.deepEqual(calls, [expected]);
  }
});

test("settles task-style services with string, typed array, and object values", async () => {
  const host = { title: "host" };
  for (const [result, value, verify] of [
    ["string", "text", resolved => assert.equal(resolved, "text")],
    ["f64[]", Float64Array.of(1.5), resolved => assert.deepEqual(resolved, [1.5])],
    ["bytes", null, resolved => assert.equal(resolved, null)],
    ["object", host, resolved => assert.strictEqual(resolved, host)],
  ]) {
    const arrays = { "f64[]": Float64Array, bytes: Uint8Array };
    const handles = createInteropHandleTable();
    const calls = [];
    const state = request({
      descriptor: descriptor({
        asyncReturn: "task", resolveExport: "resolve", rejectExport: "reject",
        cancelExport: "cancel", result,
      }),
      handles,
      getInstance: () => ({ exports: {
        resolve(asyncHandle, ...value) {
          calls.push(asyncHandle);
          verify(arrays[result] !== undefined
            ? stagedArray(state.getMemory(), value[0], value[1], arrays[result])
            : value[0] === 0 ? null : handles.get(value[0]));
        },
        reject: () => calls.push("reject"),
        cancel() {},
      } }),
      service: () => Promise.resolve(value),
    });
    assert.equal(createInteropStatusService(state)(5, 0), 0);
    await tick();
    assert.deepEqual(calls, [5]);
    // A copied value's handle ends with resolve; an object's now belongs to its wrapper.
    assert.equal(handles.count, result === "object" ? 1 : 0);
  }
});

test("rejects mistyped reference settlements and releases handles a failed resolve kept", async () => {
  for (const [result, value] of [
    ["string", 1], ["u16[]", Int16Array.of(1)], ["bytes", "text"], ["object", 1],
  ]) {
    const calls = [];
    const state = request({
      descriptor: descriptor({
        asyncReturn: "task", resolveExport: "resolve", rejectExport: "reject",
        cancelExport: "cancel", result,
      }),
      getInstance: () => ({ exports: {
        resolve: () => calls.push("resolve"), reject: () => calls.push("reject"), cancel() {},
      } }),
      service: () => Promise.resolve(value),
    });
    createInteropStatusService(state)(3, 0);
    await tick();
    assert.deepEqual(calls, ["reject"]);
  }

  for (const result of ["object", "string"]) {
    const handles = createInteropHandleTable();
    const failures = [];
    const state = request({
      descriptor: descriptor({
        asyncReturn: "task", resolveExport: "resolve", rejectExport: "reject",
        cancelExport: "cancel", result,
      }),
      handles,
      getInstance: () => ({ exports: {
        resolve() { throw new Error("resolve failed"); }, reject() {}, cancel() {},
      } }),
      observeAsyncFailure: cause => failures.push(cause),
      service: () => Promise.resolve(result === "object" ? {} : "text"),
    });
    createInteropStatusService(state)(4, 0);
    await tick();
    assert.equal(failures.length, 1);
    assert.equal(handles.count, 0);
  }
});

test("contains asynchronous guest completion failures and reports them once", async () => {
  for (const mode of ["resolve", "reject", "invalid", "observer-failure"]) {
    const failures = [];
    const state = request({
      descriptor: descriptor({
        asyncReturn: "task", resolveExport: "resolve", rejectExport: "reject",
        cancelExport: "cancel", result: "i32",
      }),
      getInstance: () => ({ exports: {
        resolve() { throw new Error("resolve failed"); },
        reject() { throw new Error("reject failed"); },
        cancel() {},
      } }),
      observeAsyncFailure(cause) {
        failures.push(cause);
        if (mode === "observer-failure") throw new Error("observer failed");
      },
      service: () => mode === "reject" || mode === "observer-failure"
        ? Promise.reject(new Error("service failed"))
        : Promise.resolve(mode === "invalid" ? "invalid" : 42),
    });
    assert.equal(createInteropStatusService(state)(17, 0), 0);
    await tick();
    assert.equal(state.pendingAsyncOperations.size, 0);
    assert.equal(failures.length, 1);
    assert.match(failures[0].message, mode === "resolve" ? /resolve/ : /reject/);
  }
});

test("rejects unavailable or synchronously failing task completion", () => {
  const asyncDescriptor = descriptor({
    asyncReturn: "task", resolveExport: "resolve", rejectExport: "reject",
    cancelExport: "cancel", result: "i32",
  });
  for (const exports of [
    {}, { resolve() {} }, { resolve() {}, reject() {} },
    { resolve() {}, reject() {}, cancel: null },
  ]) {
    const state = request({ descriptor: asyncDescriptor, getInstance: () => ({ exports }) });
    assert.equal(createInteropStatusService(state)(5, 0), 1);
  }
  const state = request({
    descriptor: asyncDescriptor,
    getInstance: () => ({ exports: { resolve() {}, reject() {}, cancel() {} } }),
    service() { throw new Error("sync failure"); },
  });
  assert.equal(createInteropStatusService(state)(5, 0), 1);
  assert.equal(state.pendingAsyncOperations.size, 0);
});

test("rejects malformed status-service composition", () => {
  const valid = request();
  for (const value of [
    null, [], {}, { ...valid, extra: true }, { ...valid, [Symbol("invalid")]: true },
    Object.defineProperty({ ...valid }, "service", { enumerable: true, get: () => valid.service }),
  ]) assert.throws(() => createInteropStatusService(value), TypeError);
  for (const value of [
    { service: null }, { getMemory: null }, { getInstance: null }, { isClosed: null },
    { assertAsyncDeliveryAvailable: null },
    { errors: null }, { errors: 1 }, { errors: { captureRejection() {}, discardPending() {} } },
    { errors: { captureThrow() {}, discardPending() {} } }, { errors: { captureThrow() {}, captureRejection() {} } },
    { observeAsyncFailure: null },
    { pendingAsyncOperations: {} },
    { staging: null }, { staging: 1 }, { staging: {} }, { staging: { stage() {} } },
  ]) assert.throws(() => createInteropStatusService({ ...valid, ...value }), TypeError);
});

test("notifies process observation after asynchronous guest delivery", async () => {
  for (const mode of ["success", "failure", "undefined-failure", "observer-failure"]) {
    const calls = [];
    const cause = mode === "undefined-failure" ? undefined : new Error("delivery failure");
    const state = request({
      descriptor: descriptor({ asyncReturn: "task", resolveExport: "resolve", rejectExport: "reject", cancelExport: "cancel", result: "i32" }),
      getInstance: () => ({ exports: {
        resolve() { calls.push("guest"); if (mode === "failure" || mode === "undefined-failure") throw cause; },
        reject() {}, cancel() {},
      } }),
      observeAsyncFailure(error) { calls.push("failure"); assert.equal(error, cause); },
      service: () => Promise.resolve(42),
    });
    const invoke = createInteropStatusService(state, error => {
      assert.equal(state.pendingAsyncOperations.size, 0);
      calls.push("observe");
      if (mode === "failure") assert.equal(error, cause);
      else if (mode === "undefined-failure") assert.notEqual(error, undefined);
      else assert.equal(error, undefined);
      if (mode === "observer-failure") throw new Error("observer failure");
    });
    assert.equal(invoke(17, 0), 0);
    await tick();
    assert.deepEqual(calls, mode === "failure" || mode === "undefined-failure"
      ? ["guest", "failure", "observe"] : ["guest", "observe"]);
  }
  assert.throws(() => createInteropStatusService(request(), null), /actions are invalid/);
  assert.throws(() => createInteropStatusService(request(), () => {}, null), /actions are invalid/);
  for (const errors of [null, "errors", { captureThrow() {}, captureRejection() {} }]) {
    assert.throws(() => createInteropStatusService(request({ errors })), /error channel is invalid/);
  }
});

test("preserves an undefined callback binding failure and reports a nonempty wake failure", async () => {
  let callback;
  const observations = [];
  const state = request({
    callbacks: [{
      module: baseDescriptor.module, importName: baseDescriptor.name,
      parameterIndex: 0, exportName: "callback", parameters: [], result: "void",
    }],
    descriptor: descriptor({ parameters: ["callback"] }),
    getInstance() { throw undefined; },
    service(value) { callback = value; },
  });
  assert.equal(createInteropStatusService(state, error => observations.push(error))(7, 0), 0);
  assert.throws(() => callback(), error => error === undefined);
  await tick();
  assert.equal(observations.length, 1);
  assert.notEqual(observations[0], undefined);
});

test("blocks external callback entry after managed process observation has finished", async () => {
  let callback;
  let available = true;
  let calls = 0;
  const invoke = createInteropStatusService(request({
    callbacks: [{
      module: baseDescriptor.module, importName: baseDescriptor.name,
      parameterIndex: 0, exportName: "callback", parameters: [], result: "void",
    }],
    descriptor: descriptor({ parameters: ["callback"] }),
    assertAsyncDeliveryAvailable() { if (!available) throw new Error("finished"); },
    getInstance: () => ({ exports: { callback() { calls++; } } }),
    service(value) { callback = value; },
  }), () => { available = false; });
  assert.equal(invoke(7, 0), 0);
  callback();
  await tick();
  assert.equal(calls, 1);
  assert.throws(() => callback(), /finished/);
  await tick();
  assert.equal(calls, 1);
});

test("blocks a queued completion when an earlier delivery settles the process", async () => {
  let available = true;
  let guestEntries = 0;
  let notifications = 0;
  const state = request({
    descriptor: descriptor({ asyncReturn: "task", resolveExport: "resolve", rejectExport: "reject", cancelExport: "cancel", result: "i32" }),
    assertAsyncDeliveryAvailable() { if (!available) throw new Error("execution finished"); },
    getInstance: () => ({ exports: {
      resolve() { guestEntries++; throw new Error("guest delivery failed"); },
      reject() { assert.fail("the successful service does not reject"); }, cancel() {},
    } }),
    service: () => Promise.resolve(42),
  });
  const invoke = createInteropStatusService(state, error => {
    if (!available) return;
    assert.notEqual(error, undefined);
    notifications++;
    available = false;
  });
  assert.equal(invoke(17, 0), 0);
  assert.equal(invoke(18, 0), 0);
  await tick();
  assert.equal(guestEntries, 1);
  assert.equal(notifications, 1);
  assert.equal(state.pendingAsyncOperations.size, 0);
});

// The runtime builds each call's values itself, so a call checks nothing it
// just built: the object-shape checks made most of a scalar call's cost.
test("checks no request shapes on each scalar call", () => {
  const memory = new WebAssembly.Memory({ initial: 1 });
  const invoke = createInteropStatusService(request({
    descriptor: descriptor({ parameters: ["u32", "f32"], result: "u64" }),
    getMemory: () => memory,
    service: (value, scale) => BigInt(value) * BigInt(Math.round(scale)),
  }));
  const describe = Object.getOwnPropertyDescriptors;
  let described = 0;
  Object.getOwnPropertyDescriptors = value => { described++; return describe(value); };
  try {
    for (let call = 0; call < 3; call++) assert.equal(invoke(call + 1, 2.0, 64), 0);
  } finally {
    Object.getOwnPropertyDescriptors = describe;
  }
  assert.equal(described, 0);
  assert.equal(new DataView(memory.buffer).getBigUint64(64, true), 6n);
});

// A result written after the memory grows lands in the new buffer.
test("writes a scalar result after memory grows", () => {
  const memory = new WebAssembly.Memory({ initial: 1, maximum: 4 });
  const invoke = createInteropStatusService(request({
    descriptor: descriptor({ parameters: ["i32"], result: "i32" }),
    getMemory: () => memory,
    service: value => value * 2,
  }));
  assert.equal(invoke(20, 64), 0);
  memory.grow(1);
  assert.equal(invoke(21, 65536 + 64), 0);
  const view = new DataView(memory.buffer);
  assert.equal(view.getInt32(64, true), 40);
  assert.equal(view.getInt32(65536 + 64, true), 42);
});

// A nullable argument arrives as its presence and value and a nullable result
// leaves as a record; a handle value's receiver releases the handle.
test("lifts and writes nullable and handle values", () => {
  const handles = createInteropHandleTable();
  const value = { key: 1 };
  let received;
  const arguments_ = createInteropStatusService(request({
    descriptor: descriptor({ parameters: ["i32?", "date?", "any"], result: "f64?" }),
    handles,
    service(...values) { received = values; return values[0] === null ? null : 2.5; },
  }));
  const state = arguments_;
  assert.equal(state(1, 7, 0, 0, handles.acquire(value), 0), 0);
  assert.deepEqual(received, [7, null, value]);
  assert.equal(handles.count, 0);
  for (const [result, returned, check] of [
    ["f64?", 2.5, view => assert.deepEqual([view.getInt32(0, true), view.getFloat64(8, true)], [1, 2.5])],
    ["i32?", null, view => assert.equal(view.getInt32(0, true), 0)],
    ["string[]", ["a", null], (view, table) => assert.deepEqual(table.get(view.getInt32(0, true)), ["a", null])],
    ["any", undefined, view => assert.equal(view.getInt32(0, true), 0)],
  ]) {
    const table = createInteropHandleTable();
    const results = request({ descriptor: descriptor({ result }), handles: table, service: () => returned });
    const memoryView = new DataView(results.getMemory().buffer);
    memoryView.setInt32(0, -1, true);
    assert.equal(createInteropStatusService(results)(0), 0);
    check(memoryView, table);
  }
  const invalid = request({ descriptor: descriptor({ result: "object[]" }), service: () => [1] });
  assert.equal(createInteropStatusService(invalid)(0), 1);
});

test("settles task-style services with nullable and handle values", async () => {
  for (const [result, value, expected] of [
    ["i32?", 7, [5, 1, 7]],
    ["i64?", null, [5, 0, 0n]],
    ["any[]", [1], [5, [1]]],
  ]) {
    const handles = createInteropHandleTable();
    const calls = [];
    const state = request({
      descriptor: descriptor({
        asyncReturn: "task", resolveExport: "resolve", rejectExport: "reject", cancelExport: "cancel", result,
      }),
      handles,
      getInstance: () => ({ exports: {
        resolve(...values) {
          calls.push(...(result === "any[]" ? [values[0], handles.get(values[1])] : values));
        },
        reject: () => calls.push("reject"),
        cancel() {},
      } }),
      service: () => Promise.resolve(value),
    });
    assert.equal(createInteropStatusService(state)(5, 0), 0);
    await tick();
    assert.deepEqual(calls, expected);
    assert.equal(handles.count, 0);
  }
});
// A failed import's JSException carries what it threw or rejected with.
test("hands a synchronous throw, a rejection and a result that cannot convert to the error channel", async () => {
  const handles = createInteropHandleTable();
  const errors = createJavaScriptErrorChannel(handles);
  const thrown = new TypeError("bad argument");
  const sync = createInteropStatusService(request({
    errors, handles, descriptor: descriptor({ parameters: [], result: "void" }),
    service() { throw thrown; },
  }));
  assert.equal(sync(0), statusAbi.hostFailureStatus);
  assert.equal(errors.services.error_pending_message(), "TypeError: bad argument");
  assert.equal(handles.get(errors.services.error_take()), thrown);

  const completions = [];
  const instance = { exports: {
    resolve: (...values) => completions.push(["resolve", ...values]),
    reject: handle => completions.push(["reject", handle, errors.services.error_pending_message(),
      handles.get(errors.services.error_take())]),
    cancel: handle => completions.push(["cancel", handle]),
  } };
  const asyncDescriptor = descriptor({
    parameters: [], result: "i32", asyncReturn: "task",
    resolveExport: "resolve", rejectExport: "reject", cancelExport: "cancel",
  });
  const reason = new DOMException("quota", "QuotaExceededError");
  const rejecting = createInteropStatusService(request({
    errors, handles, descriptor: asyncDescriptor, getInstance: () => instance,
    service: () => Promise.reject(reason),
  }));
  assert.equal(rejecting(7, 0), statusAbi.successStatus);
  const noReason = createInteropStatusService(request({
    errors, handles, descriptor: asyncDescriptor, getInstance: () => instance,
    service: () => Promise.reject(),
  }));
  assert.equal(noReason(8, 0), statusAbi.successStatus);
  const unconvertible = createInteropStatusService(request({
    errors, handles, descriptor: { ...asyncDescriptor, result: "string" }, getInstance: () => instance,
    service: () => Promise.resolve(42),
  }));
  assert.equal(unconvertible(9, 0), statusAbi.successStatus);
  await tick();
  await tick();
  assert.deepEqual(completions.map(([kind, handle, message]) => [kind, handle, message]), [
    ["reject", 7, "QuotaExceededError: quota"],
    ["reject", 8, "Error"],
    ["reject", 9, "NetWasmHostError: a string host service must return string or null"],
  ]);
  assert.equal(completions[0][3], reason);
  assert.ok(completions[1][3] instanceof Error);
});

// A callback-lowered Promise whose failure callback raises no JSException leaves no error behind for a later failure;
// one that takes it, as JSPromiseTaskSource.Reject does, gets the rejection's reason.
test("drops a callback Promise's rejection its failure callback did not take", async () => {
  for (const takes of [false, true]) {
    const handles = createInteropHandleTable();
    const errors = createJavaScriptErrorChannel(handles);
    const taken = [];
    const state = request({
      errors, handles,
      callbacks: [0, 1].map(parameterIndex => ({
        module: baseDescriptor.module, importName: baseDescriptor.name, parameterIndex,
        exportName: parameterIndex === 0 ? "success" : "failure",
        parameters: parameterIndex === 0 ? ["i32"] : [], result: "void",
      })),
      descriptor: descriptor({ parameters: ["callback", "callback"], result: "promise" }),
      getInstance: () => ({ exports: {
        success() {},
        failure() { if (takes) taken.push(errors.services.error_pending_message(), errors.services.error_take()); },
        handle_release() {},
      } }),
      service: () => Promise.reject(new TypeError("unused")),
    });
    assert.equal(createInteropStatusService(state)(7, 8, 0), 0);
    await tick();
    assert.equal(errors.services.error_pending_message(), null);
    if (takes) assert.equal(taken[0], "TypeError: unused");
  }
});

// An import of up to four parameters lifts each from its Wasm values, a nullable from two, and calls the service with
// exactly them as the request's method; the result descriptor's address is the last Wasm value.
test("lifts each argument of an import from its Wasm values, for every count of parameters", () => {
  for (const [parameters, values, expected] of [
    [[], [], []],
    [["i32"], [-1], [-1]],
    [["i32?", "u8"], [1, 7, 0x1ff], [7, 0xff]],
    [["i32?", "u8"], [0, 7, 3], [null, 3]],
    [["bool", "i32?", "f64", "char"], [1, 0, 9, 0.5, 65], [true, null, 0.5, "A"]],
    [["i16?", "i16?", "i16?", "i16?"], [1, 1, 0, 2, 1, 3, 1, -1], [1, null, 3, -1]],
    [["i32", "i32", "i32", "i32", "i32?"], [1, 2, 3, 4, 1, 5], [1, 2, 3, 4, 5]],
  ]) {
    let received;
    const state = request({
      descriptor: descriptor({ parameters, result: "i32" }),
      service() { assert.equal(this, state); received = [...arguments]; return received.length + 40; },
    });
    const invoke = createInteropStatusService(state);
    assert.equal(invoke(...values, 64), 0, parameters.join());
    assert.deepEqual(received, expected, parameters.join());
    assert.equal(new DataView(state.getMemory().buffer).getInt32(64, true), expected.length + 40);
    // A frozen function that cannot be constructed, with no prototype to change.
    assert.equal(Object.isFrozen(invoke), true);
    assert.equal(Object.hasOwn(invoke, "prototype"), false);
    assert.throws(() => new invoke(), TypeError);
  }
});

// The result descriptor's address is always the last value: a value before it that the call left out is undefined,
// never the address.
test("reads a Wasm value the call left out as undefined", () => {
  for (const parameters of [
    ["f64", "f64"], ["f64", "f64", "f64"], ["f64", "f64", "f64", "f64"], ["f64", "f64", "f64", "f64", "f64"],
  ]) {
    let received;
    const state = request({
      descriptor: descriptor({ parameters, result: "i32" }),
      service(...values) { received = values; return 1; },
    });
    const invoke = createInteropStatusService(state);
    assert.equal(invoke(0.5, 64), 0, parameters.join());
    assert.deepEqual(received, [0.5, ...parameters.slice(1).map(() => undefined)], parameters.join());
    assert.equal(new DataView(state.getMemory().buffer).getInt32(64, true), 1);
    // A void import called with no values at all, not even an address, lifts every argument as undefined.
    const empty = createInteropStatusService({ ...state, descriptor: descriptor({ parameters }) });
    assert.equal(empty(), 0);
    assert.deepEqual(received, parameters.map(() => undefined));
  }
  let present;
  const nullable = createInteropStatusService(request({
    descriptor: descriptor({ parameters: ["f64?", "f64?"] }),
    service(...values) { present = values; },
  }));
  // The second is present, but its value is the one left out.
  assert.equal(nullable(1, 0.5, 1, 64), 0);
  assert.deepEqual(present, [0.5, undefined]);
});

// A wasm64 guest's result descriptor holds the staged block's 64-bit address, then its length 8 bytes after it.
test("writes a number array result's 64-bit address for a wasm64 guest", () => {
  const wideMemory = new WebAssembly.Memory({ initial: 1 });
  let next = 4096n;
  const staging = createValueArrayStaging({
    getInstance: () => ({ exports: {
      native_alloc(size) { const address = next; next += size; return address; },
      native_free() {},
    } }),
    getMemory: () => wideMemory, runtimeModules: {}, target: "wasm64",
  });
  const state = request({
    descriptor: descriptor({ result: "i32[]" }),
    getMemory: () => wideMemory,
    service: () => [3, -4],
    staging,
    target: "wasm64",
  });
  assert.equal(createInteropStatusService(state)(0n), 0);
  const view = new DataView(wideMemory.buffer);
  assert.equal(view.getBigUint64(0, true), 4096n);
  assert.deepEqual(stagedArray(wideMemory, 4096, view.getInt32(8, true), Int32Array), [3, -4]);
});

// An argument that cannot lift fails the call before the service runs, and leaves the result unwritten; a handle
// value lifted before it has been taken and released by then.
test("fails an import whose argument cannot lift before the service runs", () => {
  for (const parameters of [["any", "i52"], ["any", "i32", "i32", "i32", "i52"]]) {
    const handles = createInteropHandleTable();
    const captured = [];
    const state = request({
      descriptor: descriptor({ parameters, result: "i32" }),
      errors: { captureThrow(cause) { captured.push(cause); }, captureRejection() {}, discardPending() {} },
      handles,
      service() { assert.fail("must not run"); },
    });
    const view = new DataView(state.getMemory().buffer);
    view.setInt32(64, -7, true);
    const values = parameters.map(() => 0);
    values[0] = handles.acquire({});
    values[values.length - 1] = 2n ** 60n;
    assert.equal(createInteropStatusService(state)(...values, 64), 1, parameters.join());
    assert.equal(captured.length, 1);
    assert.ok(captured[0] instanceof NetWasmHostError);
    assert.equal(captured[0].message, "i52 value is outside 2^53 - 1");
    assert.equal(view.getInt32(64, true), -7);
    assert.equal(handles.count, 0);
  }
});

// Everything a call keeps is its own: an import entered again while its service runs, directly or through an export,
// lifts its own arguments and writes its own result.
test("keeps the arguments and result of an import re-entered during its call apart", () => {
  for (const parameters of [["i32", "i32?"], ["i32", "i32?", "i32", "i32", "i32"]]) {
    const calls = [];
    let invoke;
    const state = request({
      descriptor: descriptor({ parameters, result: "i32" }),
      service(depth, tag) {
        calls.push(["enter", depth, tag]);
        if (depth > 0) {
          assert.equal(invoke(depth - 1, 1, depth * 10, ...parameters.slice(2).map(() => 0), 64 + depth * 8), 0);
        }
        calls.push(["leave", depth, tag]);
        return depth * 100 + tag;
      },
    });
    invoke = createInteropStatusService(state);
    assert.equal(invoke(2, 1, 7, ...parameters.slice(2).map(() => 0), 64), 0);
    assert.deepEqual(calls, [
      ["enter", 2, 7], ["enter", 1, 20], ["enter", 0, 10], ["leave", 0, 10], ["leave", 1, 20], ["leave", 2, 7]]);
    const view = new DataView(state.getMemory().buffer);
    assert.deepEqual([64, 72, 80].map(address => view.getInt32(address, true)), [207, 10, 120]);
  }
});

test("keeps an import's string arguments apart when its service calls an export that calls it again", () => {
  const memory = new WebAssembly.Memory({ initial: 1 });
  const handles = createInteropHandleTable();
  const strings = { 32: "outer", 96: "inner" };
  for (const [reference, value] of Object.entries(strings)) {
    new DataView(memory.buffer).setInt32(+reference + layout.stringLengthOffset, value.length, true);
    writeManagedInteropString({ memory, reference: +reference, target: "wasm32", targetLayout: layout, value });
  }
  const seen = [];
  let managedExport;
  const invoke = createInteropStatusService(request({
    descriptor: descriptor({ parameters: ["string", "object"], result: "string" }),
    getMemory: () => memory,
    handles,
    service(text, object) {
      seen.push([text, object.name]);
      if (text === "outer") assert.equal(managedExport({ name: "inner" }), 0);
      seen.push([text, object.name]);
      return `${text}!`;
    },
  }));
  managedExport = createManagedInteropExport({
    descriptor: { name: "reenter", parameters: ["object"], result: "i32" },
    exceptionReporter: { consumeTerminalEvent: () => null },
    getMemory: () => memory,
    handles,
    // The export's managed code calls the import again, with its own string and the object it was given.
    instance: { exports: { reenter: objectHandle => invoke(96, objectHandle, 200) } },
    target: "wasm32",
    targetLayout: layout,
  });
  const outerObject = handles.acquire({ name: "outer" });
  assert.equal(invoke(32, outerObject, 160), 0);
  assert.deepEqual(seen, [["outer", "outer"], ["inner", "inner"], ["inner", "inner"], ["outer", "outer"]]);
  const view = new DataView(memory.buffer);
  assert.deepEqual([handles.get(view.getInt32(160, true)), handles.get(view.getInt32(200, true))],
    ["outer!", "inner!"]);
});

// The descriptor is read when the import is made: one changed afterwards changes no call, and no type checked then can
// be swapped for another.
test("reads an import's descriptor once, when the import is made", () => {
  for (const parameters of [["i32", "f64"], ["i32", "f64", "f64", "f64", "f64"]]) {
    const changing = descriptor({ parameters: [...parameters], result: "i32" });
    let received;
    const state = request({ descriptor: changing, service(...values) { received = values; return 5; } });
    const invoke = createInteropStatusService(state);
    changing.parameters[0] = "string";
    changing.parameters.unshift("i32?");
    changing.result = "string";
    changing.asyncReturn = "task";
    state.descriptor = descriptor({ parameters: ["callback"], result: "promise" });
    assert.equal(invoke(0xffff_ffff, ...parameters.slice(1).map(() => 0.5), 64), 0);
    assert.deepEqual(received, [-1, ...parameters.slice(1).map(() => 0.5)]);
    assert.equal(new DataView(state.getMemory().buffer).getInt32(64, true), 5);
  }
});

test("rejects an import descriptor with no parameter list", () => {
  for (const value of [null, 1, {}, { parameters: "i32" }, { parameters: { length: 1, 0: "i32" } }]) {
    assert.throws(() => createInteropStatusService(request({ descriptor: value })), TypeError);
  }
});

// A type name is looked up only among the ABI's own types: one that names an object's property is no type at all,
// and fails the call as an unknown scalar did.
test("fails an import whose parameter or result has an unknown type, whatever its name", () => {
  for (const type of ["constructor", "__proto__", "toString", "hasOwnProperty", "valueOf"]) {
    for (const [overrides, message] of [
      [{ parameters: [type] }, `unsupported scalar type ${type}`],
      [{ parameters: ["i32", "i32", "i32", "i32", type] }, `unsupported scalar type ${type}`],
      [{ result: type }, `unsupported host-service result ${type}`],
    ]) {
      const captured = [];
      let ran = 0;
      const invoke = createInteropStatusService(request({
        descriptor: descriptor(overrides),
        errors: { captureThrow(cause) { captured.push(cause); }, captureRejection() {}, discardPending() {} },
        service() { ran++; },
      }));
      assert.equal(invoke(...(overrides.parameters ?? []).map(() => 1), 64), 1, type);
      assert.ok(captured[0] instanceof NetWasmHostError);
      assert.equal(captured[0].message, message);
      assert.equal(ran, overrides.result === undefined ? 0 : 1);
    }
  }
});
