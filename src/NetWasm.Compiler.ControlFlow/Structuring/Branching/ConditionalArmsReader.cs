// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring.Branching;

internal sealed class ConditionalArmsReader(ICilConditionalBranchClassifier conditionals) : IConditionalArmsReader
{
    private readonly ICilConditionalBranchClassifier _conditionals = conditionals ??
        throw new ArgumentNullException(nameof(conditionals));

    public ConditionalArms? Read(ControlFlowGraph graph, BasicBlock block)
    {
        var operation = block.Terminator.Operation;
        if (!_conditionals.Classify(operation))
        {
            return null;
        }
        var (taken, notTaken) = graph.GetConditionalTargets(block.Index);
        // Every conditional branch but brfalse jumps when its condition holds.
        return operation == CilOperation.BranchIfFalse ? new(notTaken, taken) : new(taken, notTaken);
    }
}
