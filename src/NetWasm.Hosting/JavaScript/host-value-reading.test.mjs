// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

import assert from "node:assert/strict";
import test from "node:test";
import * as reading from "./host-value-reading.mjs";

test("a scalar is read at its own width, and nothing beside it", () => {
  const view = new DataView(new ArrayBuffer(16));
  const fill = () => view.setBigUint64(8, 0x7fff_ffff_ffff_ffffn, true);
  for (const [read, write, value] of [
    ["readBool", () => view.setUint8(8, 1), true],
    ["readBool", () => view.setUint8(8, 0), false],
    ["readI8", () => view.setInt8(8, -2), -2],
    ["readU8", () => view.setUint8(8, 254), 254],
    ["readChar", () => view.setUint16(8, 0x41, true), "A"],
    ["readI16", () => view.setInt16(8, -3, true), -3],
    ["readU16", () => view.setUint16(8, 65_533, true), 65_533],
    ["readI32", () => view.setInt32(8, -4, true), -4],
    ["readU32", () => view.setUint32(8, 0xffff_fffc, true), 0xffff_fffc],
    ["readI64", () => view.setBigInt64(8, -5n, true), -5n],
    ["readU64", () => view.setBigInt64(8, -5n, true), 0xffff_ffff_ffff_fffbn],
    ["readI52", () => view.setBigInt64(8, -6n, true), -6],
    ["readF32", () => view.setFloat32(8, 0.5, true), 0.5],
    ["readF64", () => view.setFloat64(8, 0.1, true), 0.1],
    ["readDate", () => view.setFloat64(8, 1000, true), new Date(1000)],
  ]) {
    fill();
    write();
    assert.deepEqual(reading[read](view, 8), value, read);
  }
  fill();
  assert.throws(() => reading.readI52(view, 8), { message: "i52 value is outside 2^53 - 1" });
});
