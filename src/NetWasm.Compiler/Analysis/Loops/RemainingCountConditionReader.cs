// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// `bound - i >= minimum`, a bge back to the head (a bgt compares with minimum - 1), as upstream's unrolled span searches
// count what is left: `while ((length - index) >= 8)`, the counter rising just before the condition. Where bound and i
// are not negative on entry the subtraction cannot wrap, so the reads before the update see i from its value on entry to
// bound - minimum: bound - i starts within int's range and falls by the step on each iteration, from at least minimum, so
// it stays within range, and the condition fails before the counter could pass int.MaxValue. A negative bound or counter
// fails the test, and the loop runs as written. A minimum below 1 is left alone: bound - minimum could pass int.MaxValue.
internal sealed class RemainingCountConditionReader(ICounterUpdateReader updates) : IByRefLoopConditionReader
{
    private readonly ICounterUpdateReader _updates = updates ?? throw new ArgumentNullException(nameof(updates));

    public ByRefLoopCondition? Read(ByRefLoop loop)
    {
        ArgumentNullException.ThrowIfNull(loop);
        var instructions = loop.Body.Instructions;
        bool? inclusive = instructions[loop.Back].Operation switch
        {
            CilOperation.BranchIfGreaterThanOrEqualSigned => true,
            CilOperation.BranchIfGreaterThanSigned => false,
            _ => null,
        };
        if (inclusive is null) return null;
        var constant = Previous(instructions, loop.Back, loop.Condition);
        // A native int counter compares with the constant widened.
        var widened = constant > loop.Condition && instructions[constant].Operation == CilOperation.ConvertNativeInt;
        if (widened) constant = Previous(instructions, constant, loop.Condition);
        var subtract = Previous(instructions, constant, loop.Condition);
        var load = Previous(instructions, subtract, loop.Condition);
        if (load <= loop.Condition ||
            instructions[constant] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } } ||
            instructions[subtract].Operation != CilOperation.Subtract ||
            instructions[load] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var counter } } ||
            widened != (loop.Body.Locals[counter] == CliValueKind.NativeInt) ||
            (inclusive.Value ? value : (long)value + 1) is not (>= 1 and <= int.MaxValue and var minimum) ||
            _updates.Read(loop, counter) is not var (update, store, _))
        {
            return null;
        }
        ImmutableArray<CilInstruction> bound = [.. instructions.AsSpan(loop.Condition, load - loop.Condition)];
        // (bound | i) < 0: either is negative.
        var failure = bound.ToBuilder();
        failure.Add(Instruction(CilOperation.LoadLocal, new CilOperand.Index(counter)));
        failure.Add(Instruction(CilOperation.BitwiseOr, new CilOperand.None()));
        failure.Add(Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(0)));
        if (widened) failure.Add(Instruction(CilOperation.ConvertNativeInt, new CilOperand.None()));
        failure.Add(Instruction(CilOperation.CompareLessThanSigned, new CilOperand.None()));
        return new(counter, update, store, loop.Head, update, bound,
            [Instruction(CilOperation.LoadLocal, new CilOperand.Index(counter))], 0, bound, -(int)minimum, failure.ToImmutable());
    }

    // The instruction before index, past any nops, or first when there is none from first on.
    private static int Previous(ImmutableArray<CilInstruction> instructions, int index, int first)
    {
        do index--;
        while (index > first && instructions[index].Operation == CilOperation.Nop);
        return index;
    }

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
