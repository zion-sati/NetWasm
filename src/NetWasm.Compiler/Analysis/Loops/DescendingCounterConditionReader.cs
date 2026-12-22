// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// `i >= bound`, a bge back to the head (a bgt reads bound + 1 as its least value), with the counter falling by c just
// before the condition, as `for (i = n - 1; i >= 0; i--)` compiles: the reads before the update see i from bound (or
// bound + 1) to its value on entry. The counter must not pass int.MinValue on its way below the bound, so a least value
// below int.MinValue + c fails (a bound of int.MinValue itself, for a step of 1, would wrap the counter and loop on).
internal sealed class DescendingCounterConditionReader(IStandaloneExpressionClassifier expressions, ICounterUpdateReader updates) : IByRefLoopConditionReader
{
    private readonly IStandaloneExpressionClassifier _expressions =
        expressions ?? throw new ArgumentNullException(nameof(expressions));
    private readonly ICounterUpdateReader _updates = updates ?? throw new ArgumentNullException(nameof(updates));

    public ByRefLoopCondition? Read(ByRefLoop loop)
    {
        ArgumentNullException.ThrowIfNull(loop);
        var instructions = loop.Body.Instructions;
        int? exclusive = instructions[loop.Back].Operation switch
        {
            CilOperation.BranchIfGreaterThanOrEqualSigned => 0,
            CilOperation.BranchIfGreaterThanSigned => 1,
            _ => null,
        };
        if (exclusive is not { } above ||
            instructions[loop.Condition] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var counter } } ||
            loop.Body.Locals[counter] != CliValueKind.I4 ||
            _updates.Read(loop, counter) is not var (load, store, step))
        {
            return null;
        }
        ImmutableArray<CilInstruction> bound = [.. instructions.AsSpan(loop.Condition + 1, loop.Back - loop.Condition - 1)];
        // The bound is what the condition compares the counter with, alone: in `i - 1 >= n` the rest takes from the counter.
        if (!_expressions.IsStandalone(bound)) return null;
        var failure = ImmutableArray.CreateBuilder<CilInstruction>();
        failure.AddRange(bound);
        failure.Add(Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(int.MinValue + step - above)));
        failure.Add(Instruction(CilOperation.CompareLessThanSigned, new CilOperand.None()));
        return new(counter, load, store, loop.Head, load, bound, bound, above,
            [Instruction(CilOperation.LoadLocal, new CilOperand.Index(counter))], 0, failure.ToImmutable());
    }

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
