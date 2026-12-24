// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

internal sealed class LoopStartReader : ILoopStartReader
{
    public int? Read(ImmutableArray<CilInstruction> instructions, int jump, int counter, LoopFacts facts) =>
        jump >= 2 &&
        instructions[jump - 1] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var stored } } &&
        stored == counter &&
        instructions[jump - 2] is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var start } } &&
        !facts.Entered.Contains(instructions[jump - 1].Offset) && !facts.Entered.Contains(instructions[jump].Offset)
            ? start
            : null;
}
