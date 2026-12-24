// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Constants;

// One test of a lowered switch: the value it compares with. The decoder lowers a switch to a test per case
// (CilSwitchLowerer), each `dup; ldc.i4 i; bne.un next; pop; br case`, one after another after the instruction that
// pushes the switched-on value, and a pop before the default.
internal readonly record struct LoweredSwitchTest(int Value)
{
    // The instructions one test takes.
    internal const int Length = 5;
}
