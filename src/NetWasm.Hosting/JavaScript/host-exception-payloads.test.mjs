// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import { captureManagedException, exceptionReader } from "./host-exception-payloads.mjs";

const create = loadArtifacts => ({
  memory: new WebAssembly.Memory({ initial: 1 }), stringDataOffset: 8, stackTraceSymbols: [], loadArtifacts,
});

test("a captured exception is stored by handle and read once", async () => {
  const host = create(async () => null);
  const handle = captureManagedException(host)(9, 0, 0, 0, 0);
  const payload = await exceptionReader(host)(handle);
  assert.deepEqual([payload.typeId, payload.typeName], [9, null]);
  assert.throws(() => host.handles.get(handle));
});

test("an instance loads its type names once, for the first exception it reads", async () => {
  let loads = 0;
  const host = create(async () => { loads++; return null; });
  const capture = captureManagedException(host);
  assert.equal(loads, 0);
  for (const typeId of [3, 4]) assert.equal((await exceptionReader(host)(capture(typeId, 0, 0, 0, 0))).typeId, typeId);
  assert.equal(loads, 1);
});
