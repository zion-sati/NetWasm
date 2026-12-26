// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

// The integer operations whose operands can trade places.
internal static class WasmCommutativeOperations
{
    public static bool Contains(byte opcode) => opcode is
        0x6A or 0x6C or 0x71 or 0x72 or 0x73 or // i32 add, mul, and, or, xor
        0x7C or 0x7E or 0x83 or 0x84 or 0x85; // i64 add, mul, and, or, xor
}
