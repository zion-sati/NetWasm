// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A null test is a branch on the object, or ldnull and a comparison. One whose answer is known drops the value, still
// evaluated, and becomes the answer. One a nullable's field decides reads that field in the box's place and tests it
// against zero instead of null.
internal sealed class BoxedNullTestFolder : IBoxedNullTestFolder
{
    public bool TryFold(
        ImmutableArray<CilInstruction> operations,
        int box,
        int test,
        BoxPresence presence,
        IDictionary<int, CilInstruction> rewritten)
    {
        ArgumentNullException.ThrowIfNull(presence);
        ArgumentNullException.ThrowIfNull(rewritten);
        if (test >= operations.Length) return false;
        var first = operations[test];
        var branches = first.Operation is CilOperation.BranchIfTrue or CilOperation.BranchIfFalse;
        if (!branches && (first.Operation != CilOperation.LoadNull || test + 1 >= operations.Length ||
            operations[test + 1].Operation is not (CilOperation.CompareEqual or CilOperation.CompareGreaterThanUnsigned)))
        {
            return false;
        }
        var boxed = operations[box];
        if (presence is BoxPresence.WhenSet { HasValue: var hasValue })
        {
            rewritten[boxed.Offset] = boxed with { Operation = CilOperation.LoadField, Operand = new CilOperand.FieldInstance(hasValue) };
            if (!branches) rewritten[first.Offset] = Constant(first, false);
            return true;
        }
        var present = presence is BoxPresence.Always;
        rewritten[boxed.Offset] = boxed with { Operation = CilOperation.Pop, Operand = new CilOperand.None() };
        if (branches)
        {
            rewritten[first.Offset] = first.Operation == CilOperation.BranchIfTrue == present
                ? first with { Operation = CilOperation.Branch }
                : Nop(first);
            return true;
        }
        var comparison = operations[test + 1];
        rewritten[first.Offset] = Constant(first, comparison.Operation == CilOperation.CompareGreaterThanUnsigned == present);
        rewritten[comparison.Offset] = Nop(comparison);
        return true;
    }

    private static CilInstruction Constant(CilInstruction instruction, bool value) =>
        instruction with { Operation = CilOperation.LoadInt32, Operand = new CilOperand.ConstantI4(value ? 1 : 0) };

    private static CilInstruction Nop(CilInstruction instruction) =>
        instruction with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
}
