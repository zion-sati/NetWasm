// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { commandModules } from "./host-command.test-support.mjs";
import { NetWasmExitError } from "./managed-errors.mjs";
import { createRawAdapterLink } from "./raw-adapter-link.mjs";

const compiled = await WebAssembly.compile(commandModules.adapted);
const metadata = Object.freeze({
  abiVersion: 2, bindingIdentities: [{ module: "app:clock/time@1.0.0", name: "later" }], requiredCapabilities: ["canonical"],
  target: "wasm32", witSourceFingerprint: `sha256:${"1".repeat(64)}`,
});

async function link(providers) {
  const seen = { failures: [], halted: [] };
  const adapter = {
    rawAdapterMetadata: metadata,
    createAdapter({ canonical }) {
      seen.canonical = canonical;
      const later = () => canonical.componentModel.callAsync(() => canonical.providers.time.later(), () => {});
      return { imports: { "app:clock/time@1.0.0": { later } }, metadata };
    },
  };
  const host = { closing: [], fail: cause => seen.failures.push(cause), halt: cause => seen.halted.push(cause) };
  const made = createRawAdapterLink({ adapter, providers });
  const imports = made.createImports(host);
  const instance = await WebAssembly.instantiate(compiled, { test: { run() {}, resume() {}, code() {} } });
  made.bindInstance(instance);
  return { host, imports, instance, seen };
}

test("the program calls what its adapter has, over the instance's memory", async () => {
  const { imports, instance, seen } = await link({});
  assert.deepEqual(Object.keys(imports), ["app:clock/time@1.0.0", "$root"]);
  assert.equal(seen.canonical.memory(), instance.exports.cm32p2_memory);
  assert.equal(seen.canonical.reallocate(0, 0, 1, 1), 64);
});

test("the program's loop takes the events of calls that end later", async () => {
  const { host, imports } = await link({ time: { later: async () => 1 } });
  const { $root: root } = imports;
  const set = root["[waitable-set-new]"]();
  const call = imports["app:clock/time@1.0.0"].later() >>> 4;
  root["[waitable-join]"](call, set);
  assert.equal(host.waits.take(set), undefined);
  await new Promise(resolve => host.waits.observe(resolve));
  assert.deepEqual(host.waits.take(set), [1, call, 2]);
});

test("a call that fails ends the run", async () => {
  const broken = new Error("no clock");
  const { host, imports, seen } = await link({ time: { later: () => Promise.reject(broken) } });
  host.waits.observe(() => assert.fail("a failure is no event"));
  imports["app:clock/time@1.0.0"].later();
  await new Promise(resolve => setTimeout(resolve, 0));
  assert.deepEqual(seen.failures, [broken]);
});

test("the program's exit ends the instance, with its code", async () => {
  const { seen } = await link({ "wasi:cli/exit@0.3.2": { exit() {}, exitWithCode() {} } });
  const { exit, exitWithCode } = seen.canonical.providers["wasi:cli/exit@0.3.2"];
  for (const action of [() => exitWithCode(7), () => exit({ tag: "err" }), () => exit({ tag: "ok" })]) {
    assert.throws(action, NetWasmExitError);
  }
  assert.deepEqual(seen.halted.map(error => error.exitCode), [7, 1, 0]);
});

test("closing the host closes the adapter", async () => {
  const { host, seen } = await link({});
  for (const close of host.closing) close();
  assert.throws(() => seen.canonical.memory(), /closed/);
});
