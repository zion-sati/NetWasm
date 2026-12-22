// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

// The test passes on entry when, as `for (k = c1; k < c2; k++)` compiles, a constant is stored to the counter just
// before the entry jump, nothing else lands on the store or the jump, and the test is only a comparison of the counter
// with a constant, in either order, that holds for it. The counter must be a 32-bit integer local, which loads the
// constant it stored; a narrower one loads it truncated.
internal sealed class LoopEntryProver(IComparisonOperationDecider<long> comparisons, ISlotDeclaredTypeReader slots) : ILoopEntryProver
{
    private readonly IComparisonOperationDecider<long> _comparisons =
        comparisons ?? throw new ArgumentNullException(nameof(comparisons));
    private readonly ISlotDeclaredTypeReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public bool Enters(CilMethodBody body, MethodBranchLayout layout, RoslynLoop loop)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(layout);
        var instructions = layout.Instructions;
        if (loop.Jump < 2 || loop.End != loop.Condition + 2 ||
            instructions[loop.Jump - 2] is not { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var start } } ||
            instructions[loop.Jump - 1] is not { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var counter } } ||
            layout.LandedBefore[loop.Jump + 1] != layout.LandedBefore[loop.Jump - 1] ||
            _slots.Read(body, (false, counter))?.CanonicalName is not ("primitive:i4" or "primitive:u4") ||
            Value(instructions[loop.Condition], counter, start) is not { } left ||
            Value(instructions[loop.Condition + 1], counter, start) is not { } right)
        {
            return false;
        }
        return _comparisons.Decide(instructions[loop.End].Operation, left, right) ?? false;
    }

    // The counter's value on entry, or a constant; null for anything else.
    private static int? Value(CilInstruction instruction, int counter, int start) => instruction switch
    {
        { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } when local == counter => start,
        { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var constant } } => constant,
        _ => null,
    };
}
