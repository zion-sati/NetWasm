// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// `i >= minimum`, a bge back to the head (a bgt compares with minimum - 1), with the counter falling by c as the body's
// first statement, as upstream's searches count what is left down: `while (length >= 8) { length -= 8; ... }` and the
// tail's `while (length > 0) { length--; ... }`. The body runs only after the condition held, so the reads after the
// update see i - c from minimum - c to the counter's value on entry less c; the counter only falls while it is at least
// minimum, so it never wraps. The condition needs no test of its own. A minimum below 1 is left alone.
internal sealed class FallingCounterConditionReader(ICounterUpdateReader updates) : IByRefLoopConditionReader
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
        if (inclusive is null ||
            instructions[loop.Condition] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var counter } })
        {
            return null;
        }
        var native = loop.Body.Locals[counter] == CliValueKind.NativeInt;
        var constant = loop.Condition + 1;
        var end = native ? constant + 2 : constant + 1;
        if (end != loop.Back ||
            instructions[constant] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } } ||
            (native && instructions[constant + 1].Operation != CilOperation.ConvertNativeInt) ||
            (inclusive.Value ? value : (long)value + 1) is not (>= 1 and <= int.MaxValue and var minimum) ||
            _updates.Read(loop, counter) is not var (load, store, step))
        {
            return null;
        }
        ImmutableArray<CilInstruction> bound = [.. instructions.AsSpan(constant, end - constant)];
        var lowest = ImmutableArray.CreateBuilder<CilInstruction>();
        lowest.Add(Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4((int)minimum - step)));
        if (native) lowest.Add(Instruction(CilOperation.ConvertNativeInt, new CilOperand.None()));
        return new(counter, load, store, store + 1, loop.Condition, bound,
            lowest.ToImmutable(), 0, [Instruction(CilOperation.LoadLocal, new CilOperand.Index(counter))], -step, []);
    }

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
