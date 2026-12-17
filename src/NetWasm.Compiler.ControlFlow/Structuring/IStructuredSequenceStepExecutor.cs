// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structured;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow.Structuring;

internal interface IStructuredSequenceStepExecutor
{
    // Heap-recursive on the state's stack (ControlFlowStructuringState.Calls): yields the builds nested in the step as
    // calls to the builder and returns the StructuredSequenceStepResult.
    IEnumerable<HeapCall<object?>> Structure(
        IStructuredControlFlowBuilder structuredControlFlowBuilder,
        ControlFlowStructuringState state,
        int currentBlockOffset,
        int? stop,
        ImmutableHashSet<int> allowed,
        HashSet<int> path,
        ImmutableArray<StructuredRegionDraft>.Builder regions);
}

// A step taken outside the builder runs to completion on the state's heap stack.
internal static class StructuredSequenceStepExecutorExtensions
{
    public static StructuredSequenceStepResult Execute(
        this IStructuredSequenceStepExecutor executor,
        IStructuredControlFlowBuilder structuredControlFlowBuilder,
        ControlFlowStructuringState state,
        int currentBlockOffset,
        int? stop,
        ImmutableHashSet<int> allowed,
        HashSet<int> path,
        ImmutableArray<StructuredRegionDraft>.Builder regions)
    {
        ArgumentNullException.ThrowIfNull(executor);
        ArgumentNullException.ThrowIfNull(state);
        return (StructuredSequenceStepResult)state.Calls.Run(executor.Structure(
            structuredControlFlowBuilder,
            state,
            currentBlockOffset,
            stop,
            allowed,
            path,
            regions))!;
    }
}
