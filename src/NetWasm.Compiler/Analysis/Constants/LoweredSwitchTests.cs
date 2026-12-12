// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// The decoder lowers a switch to a test per case (CilSwitchLowerer), each `dup; ldc.i4 i; bne.un next; pop; br case`,
// one after another after the instruction that pushes the switched-on value, and a pop before the default. The value
// stays on the stack from test to test, so branch folding, which reads one block's stack, sees no constant in a later
// test; ConstantSwitchRewriter and ConstantArgumentProgramReducer read the chain as a whole.
internal static class LoweredSwitchTests
{
    // The instructions one test takes.
    internal const int Length = 5;

    // How many branches enter each offset.
    internal static Dictionary<int, int> Entries(ImmutableArray<CilInstruction> instructions)
    {
        var entries = new Dictionary<int, int>();
        foreach (var instruction in instructions)
        {
            if (instruction.Operand is CilOperand.BranchTarget { Offset: var target })
            {
                entries[target] = entries.GetValueOrDefault(target) + 1;
            }
        }
        return entries;
    }

    // Whether a test starts at the index: the first right after the switched-on value, which no branch enters, or a
    // later one, which only the test before it enters (its bne.un).
    internal static bool IsTest(ImmutableArray<CilInstruction> instructions, int at, Dictionary<int, int> entries, bool first) =>
        at + 4 < instructions.Length &&
        instructions[at].Operation == CilOperation.Duplicate &&
        entries.GetValueOrDefault(instructions[at].Offset) == (first ? 0 : 1) &&
        instructions[at + 1] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 } &&
        instructions[at + 2] is { Operation: CilOperation.BranchIfNotEqual, Operand: CilOperand.BranchTarget { Offset: var next } } &&
        next == instructions[at + 4].NextOffset &&
        instructions[at + 3].Operation == CilOperation.Pop &&
        instructions[at + 4].Operation == CilOperation.Branch;

    // The value the test at the index compares with.
    internal static int Value(ImmutableArray<CilInstruction> instructions, int test) =>
        ((CilOperand.ConstantI4)instructions[test + 1].Operand).Value;
}
