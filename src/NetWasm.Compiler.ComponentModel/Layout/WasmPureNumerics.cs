// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

// The numeric instructions without a prefix that cannot trap: constants, comparisons, arithmetic and conversions. An
// integer division or a truncation to an integer can.
internal static class WasmPureNumerics
{
    public static bool Contains(byte opcode) =>
        opcode is >= 0x41 and <= 0xC4 and not (>= 0x6D and <= 0x70 or >= 0x7F and <= 0x82 or >= 0xA8 and <= 0xAB or >= 0xAE and <= 0xB1);
}
