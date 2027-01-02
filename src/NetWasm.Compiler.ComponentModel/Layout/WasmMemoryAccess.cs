// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

// A scalar load or store of a function body: the bytes it reads or writes from its address operand plus its static
// offset. Whole when those are a value of the type as it is on the stack, with nothing extended or cut.
public readonly record struct WasmMemoryAccess(byte Opcode, int Width, bool Stores, bool Whole, byte Type, ulong StaticOffset);
