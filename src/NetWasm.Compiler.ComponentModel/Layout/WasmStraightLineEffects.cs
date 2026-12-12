// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.ComponentModel.Layout;

// What an instruction that cannot branch takes from the stack and leaves on it: local and global access, constants,
// drop and select, loads and stores, and the numeric instructions without a prefix. A run of them is straight-line
// code whose stack use can be followed by counting.
internal static class WasmStraightLineEffects
{
    private static readonly (sbyte Pops, sbyte Pushes)[] Effects = Table();

    public static bool TryGet(byte opcode, out int pops, out int pushes)
    {
        (pops, pushes) = Effects[opcode];
        return pops >= 0;
    }

    private static (sbyte, sbyte)[] Table()
    {
        var effects = new (sbyte, sbyte)[256];
        Array.Fill(effects, ((sbyte)-1, (sbyte)-1));
        void Set(int first, int last, sbyte pops, sbyte pushes)
        {
            for (var opcode = first; opcode <= last; opcode++) effects[opcode] = (pops, pushes);
        }
        Set(0x1A, 0x1A, 1, 0); // drop
        Set(0x1B, 0x1B, 3, 1); // select
        Set(0x20, 0x20, 0, 1); // local.get
        Set(0x21, 0x21, 1, 0); // local.set
        Set(0x22, 0x22, 1, 1); // local.tee
        Set(0x23, 0x23, 0, 1); // global.get
        Set(0x24, 0x24, 1, 0); // global.set
        Set(0x28, 0x35, 1, 1); // loads
        Set(0x36, 0x3E, 2, 0); // stores
        Set(0x41, 0x44, 0, 1); // constants
        Set(0x45, 0x45, 1, 1); // i32.eqz
        Set(0x46, 0x4F, 2, 1); // i32 comparisons
        Set(0x50, 0x50, 1, 1); // i64.eqz
        Set(0x51, 0x66, 2, 1); // i64, f32 and f64 comparisons
        Set(0x67, 0x69, 1, 1); // i32 clz, ctz, popcnt
        Set(0x6A, 0x78, 2, 1); // i32 arithmetic
        Set(0x79, 0x7B, 1, 1); // i64 clz, ctz, popcnt
        Set(0x7C, 0x8A, 2, 1); // i64 arithmetic
        Set(0x8B, 0x91, 1, 1); // f32 unary
        Set(0x92, 0x98, 2, 1); // f32 arithmetic
        Set(0x99, 0x9F, 1, 1); // f64 unary
        Set(0xA0, 0xA6, 2, 1); // f64 arithmetic
        Set(0xA7, 0xC4, 1, 1); // conversions and sign extensions
        return effects;
    }
}
