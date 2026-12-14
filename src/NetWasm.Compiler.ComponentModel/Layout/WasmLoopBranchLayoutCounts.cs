// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.ComponentModel.Layout;

// What the loop layout changed in a module: the conditional exits it moved into if arms, without and with values, the
// back-edge tests it copied into both arms of a loop's last if; and what it left: the tests longer than
// WasmLoopBodyPlanner.MaxCopiedTestBytes, and the exits whose target can only trap.
public readonly record struct WasmLoopBranchLayoutCounts(
    int Exits = 0,
    int ValueExits = 0,
    int CopiedTests = 0,
    int TestsOverLimit = 0,
    int TrapExits = 0)
{
    public int Changed => Exits + ValueExits + CopiedTests;

    public static WasmLoopBranchLayoutCounts operator +(
        WasmLoopBranchLayoutCounts left,
        WasmLoopBranchLayoutCounts right) =>
        new(left.Exits + right.Exits, left.ValueExits + right.ValueExits, left.CopiedTests + right.CopiedTests,
            left.TestsOverLimit + right.TestsOverLimit, left.TrapExits + right.TrapExits);
}
