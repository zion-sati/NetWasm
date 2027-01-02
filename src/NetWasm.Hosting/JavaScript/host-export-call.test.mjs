// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { enterExport, exportFailure } from "./host-export-call.mjs";
import { createInteropHandleTable } from "./interop-handle-table.mjs";
import { createJavaScriptErrorChannel } from "./javascript-error-channel.mjs";
import { NetWasmHostError, NetWasmManagedError } from "./managed-errors.mjs";

function createHost({ event, active = 0 } = {}) {
  const handles = createInteropHandleTable(), crashes = [], cleared = [];
  return {
    crashes, cleared, handles, errors: createJavaScriptErrorChannel(handles),
    reporter: { consumeTerminalEvent: () => event },
    fail: cause => crashes.push(cause),
    exports: {
      exception_get_active: () => active, exception_get_active_type_id: () => 42,
      exception_clear_active: () => cleared.push(true),
    },
  };
}

function overflow() {
  try { return overflow(); } catch (cause) { return cause; }
}

const foreign = () => new WebAssembly.Exception(new WebAssembly.Tag({ parameters: [] }), []);

test("a call checks the session and its arguments before it enters", () => {
  const calls = [];
  const host = { assertAvailable: () => calls.push("available"), enterExport: () => (calls.push("enter"), "leave") };
  assert.equal(enterExport(host, "add", 1, 2), "leave");
  assert.throws(() => enterExport(host, "add", 3, 2),
    { name: "NetWasmHostError", message: "managed export add received an invalid argument count" });
  assert.deepEqual(calls, ["available", "enter", "available"]);
});

test("a trap or a call stack that ran out ends the session and reaches the caller as it is", () => {
  for (const cause of [new WebAssembly.RuntimeError("unreachable"), overflow()]) {
    const host = createHost();
    assert.throws(() => exportFailure(host, "run", cause), error => error === cause);
    assert.deepEqual(host.crashes, [cause]);
  }
});

test("a managed exception that trapped after its report leaves the session usable", () => {
  const cause = new WebAssembly.RuntimeError("unreachable");
  const host = createHost({ event: { typeId: 7 } });
  assert.throws(() => exportFailure(host, "run", cause),
    error => error instanceof NetWasmManagedError && error.managedType === 7 && error.cause === cause);
  assert.deepEqual([host.crashes.length, host.cleared.length], [0, 1]);
});

test("a managed exception that left the module names its type", () => {
  const cause = foreign(), host = createHost({ active: 1 });
  assert.throws(() => exportFailure(host, "run", cause),
    error => error instanceof NetWasmManagedError && error.managedType === 42 && error.cause === cause);
  assert.equal(host.cleared.length, 1);
});

test("a host error is thrown, and any other error is the call's managed failure", () => {
  const refused = new NetWasmHostError("wrong value"), host = createHost();
  assert.throws(() => exportFailure(host, "run", refused), error => error === refused);
  for (const cause of [foreign(), new TypeError("other")]) {
    const failure = exportFailure(host, "run", cause);
    assert.ok(failure instanceof NetWasmManagedError && failure.cause === cause);
  }
  assert.deepEqual(host.crashes, []);
});

test("a JavaScript error the exception held takes the failure's place", () => {
  const held = new RangeError("held");
  const host = createHost({ event: { typeId: 7 } });
  host.errors.services.error_offer_export(host.handles.acquire(held));
  assert.throws(() => exportFailure(host, "run", new WebAssembly.RuntimeError("unreachable")), error => error === held);
  host.errors.services.error_offer_export(host.handles.acquire(held));
  assert.equal(exportFailure(host, "run", new TypeError("other")), held);
});
