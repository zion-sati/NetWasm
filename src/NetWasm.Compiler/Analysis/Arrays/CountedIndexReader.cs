// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// An offset whose size passes MaximumOffset is left out, so a test of the counter's range plus it never passes a long.
internal sealed class CountedIndexReader : ICountedIndexReader
{
    internal const int MaximumOffset = 1 << 24;

    public CountedIndex? Read(
        ImmutableArray<CilInstruction> instructions, StackValueOrigins values, ValidatedControlFlowGraph controlFlow, int end)
    {
        if (Counter(instructions[end]) is { } alone) return new(end, alone, 0);
        var operation = instructions[end].Operation;
        if (operation is not (CilOperation.Add or CilOperation.Subtract) ||
            !controlFlow.InstructionEntryStacks.TryGetValue(instructions[end].Offset, out var stack) ||
            values.SoleProducer(end, stack.Length - 2) is not { } left ||
            values.SoleProducer(end, stack.Length - 1) is not { } right)
        {
            return null;
        }
        if (Counter(instructions[left]) is { } counter && Constant(instructions[right]) is { } constant)
        {
            return new(left, counter, operation == CilOperation.Add ? constant : -constant);
        }
        // `k + i`: a constant subtracted from is no index of the counter's.
        return operation == CilOperation.Add && Constant(instructions[left]) is { } addend &&
            Counter(instructions[right]) is { } added
                ? new(right, added, addend)
                : null;
    }

    private static int? Counter(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } ? local : null;

    private static int? Constant(CilInstruction instruction) =>
        instruction is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: >= -MaximumOffset and <= MaximumOffset and var value } }
            ? value
            : null;
}
