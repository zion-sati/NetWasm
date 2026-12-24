// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// `i <= bound`, a ble back to the head, as `for (i = ...; i <= n; i++)` compiles, with the counter rising by c just before
// the condition: the reads before the update see i from its value on entry to bound. The counter must not pass
// int.MaxValue on its way past the bound, so bound > int.MaxValue - c fails (a bound of int.MaxValue itself, for a step
// of 1, would wrap the counter and loop on).
internal sealed class InclusiveCounterConditionReader(IStandaloneExpressionClassifier expressions, ICounterUpdateReader updates) : IByRefLoopConditionReader
{
    private readonly IStandaloneExpressionClassifier _expressions =
        expressions ?? throw new ArgumentNullException(nameof(expressions));
    private readonly ICounterUpdateReader _updates = updates ?? throw new ArgumentNullException(nameof(updates));

    public ByRefLoopCondition? Read(ByRefLoop loop)
    {
        ArgumentNullException.ThrowIfNull(loop);
        var instructions = loop.Body.Instructions;
        if (instructions[loop.Back].Operation != CilOperation.BranchIfLessThanOrEqualSigned ||
            instructions[loop.Condition] is not { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var counter } } ||
            _updates.Read(loop, counter) is not var (load, store, step))
        {
            return null;
        }
        var native = loop.Body.Locals[counter] == CliValueKind.NativeInt;
        ImmutableArray<CilInstruction> bound = [.. instructions.AsSpan(loop.Condition + 1, loop.Back - loop.Condition - 1)];
        // The bound is what the condition compares the counter with, alone: in `i + 3 < n` the rest adds to the counter.
        if (!_expressions.IsStandalone(bound)) return null;
        var failure = ImmutableArray.CreateBuilder<CilInstruction>();
        failure.AddRange(bound);
        failure.Add(Instruction(CilOperation.LoadInt32, new CilOperand.ConstantI4(int.MaxValue - step)));
        if (native) failure.Add(Instruction(CilOperation.ConvertNativeInt, new CilOperand.None()));
        failure.Add(Instruction(CilOperation.CompareGreaterThanSigned, new CilOperand.None()));
        return new(counter, load, store, loop.Head, load, bound,
            [Instruction(CilOperation.LoadLocal, new CilOperand.Index(counter))], 0, bound, 0, failure.ToImmutable());
    }

    private static CilInstruction Instruction(CilOperation operation, CilOperand operand) => new(0, 1, operation, operand);
}
