// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

// The integer operations an address may be computed with ahead of the code that uses it: none can trap.
internal static class WasmAddressOperations
{
    public static bool Contains(byte opcode) => opcode is
        >= 0x6A and <= 0x6C or // i32 add, sub, mul
        >= 0x71 and <= 0x76 or // i32 and, or, xor, shl, shr_s, shr_u
        >= 0x7C and <= 0x7E or // i64 add, sub, mul
        >= 0x83 and <= 0x88 or // i64 and, or, xor, shl, shr_s, shr_u
        0xA7 or 0xAC or 0xAD;  // i32.wrap_i64, i64.extend_i32_s, i64.extend_i32_u
}
