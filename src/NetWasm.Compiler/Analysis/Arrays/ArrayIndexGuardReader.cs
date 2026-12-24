// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays;

internal sealed class ArrayIndexGuardReader(IArrayStackValueReader values) : IArrayIndexGuardReader
{
    private readonly IArrayStackValueReader _values = values ?? throw new ArgumentNullException(nameof(values));

    public ArrayIndexGuard? Read(ValidatedControlFlowGraph controlFlow, BasicBlock block, IReadOnlySet<Slot> exposed)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        ArgumentNullException.ThrowIfNull(block);
        ArgumentNullException.ThrowIfNull(exposed);
        var branch = block.Instructions[^1];
        if (branch.Operation is not (CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned or
            CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfLessThanOrEqualUnsigned))
        {
            return null;
        }
        // The validator records the stack each reached instruction starts with; a branch's has its two operands.
        var stack = controlFlow.InstructionEntryStacks[branch.Offset];
        if (stack[^1] is not (CliValueKind.I4 or CliValueKind.NativeInt) || stack[^2] is not (CliValueKind.I4 or CliValueKind.NativeInt))
        {
            return null;
        }
        var values = _values.Read(controlFlow, block, exposed);
        if (values.Count < 2) return null;
        var lengthFirst = branch.Operation is CilOperation.BranchIfGreaterThanUnsigned or CilOperation.BranchIfLessThanOrEqualUnsigned;
        var (index, length) = lengthFirst ? (values[^1], values[^2]) : (values[^2], values[^1]);
        if (index.Kind != ArrayStackValueKind.Slot || length.Kind != ArrayStackValueKind.Length) return null;
        var (taken, notTaken) = controlFlow.Graph.GetConditionalTargets(block.Index);
        if (taken == notTaken) return null;
        var holdsWhenTaken = branch.Operation is CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfGreaterThanUnsigned;
        return new ArrayIndexGuard(holdsWhenTaken ? taken : notTaken, new ArrayIndexBound(length.Slot, index.Slot));
    }
}
