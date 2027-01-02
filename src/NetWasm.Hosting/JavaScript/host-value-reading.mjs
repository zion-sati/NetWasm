// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

// A scalar read from memory at its own width, one function a type.

import { safeNumber } from "./interop-safe-number.mjs";

export const readBool = (view, address) => view.getUint8(address) !== 0;
export const readI8 = (view, address) => view.getInt8(address);
export const readU8 = (view, address) => view.getUint8(address);
export const readChar = (view, address) => String.fromCharCode(view.getUint16(address, true));
export const readI16 = (view, address) => view.getInt16(address, true);
export const readU16 = (view, address) => view.getUint16(address, true);
export const readI32 = (view, address) => view.getInt32(address, true);
export const readU32 = (view, address) => view.getUint32(address, true);
export const readI64 = (view, address) => view.getBigInt64(address, true);
export const readU64 = (view, address) => view.getBigUint64(address, true);
export const readI52 = (view, address) => safeNumber(view.getBigInt64(address, true));
export const readF32 = (view, address) => view.getFloat32(address, true);
export const readF64 = (view, address) => view.getFloat64(address, true);
export const readDate = (view, address) => new Date(view.getFloat64(address, true));
