// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// How a case of the branch table reaches the target it transitions to: by a branch straight to the case below it when that
// case is a block, or an exit with no code of its own, and otherwise by dispatching again.
internal sealed class DispatcherTransitionPlanner : IDispatcherTransitionPlanner
{
    public DispatcherTransitionPlan? Plan(
        StructuredBlockId? target,
        int sourceIndex,
        ImmutableArray<DispatcherCandidate> candidates,
        IReadOnlyDictionary<int, int> indices)
    {
        ArgumentNullException.ThrowIfNull(indices);
        if (target is not { } successor)
        {
            return null;
        }

        uint? directDepth = null;
        var exit = false;
        if (indices.TryGetValue(successor.Value, out var targetIndex) &&
            targetIndex < sourceIndex)
        {
            var candidate = candidates[targetIndex];
            if (candidate.Block is not null || candidate.Exit!.Body.Regions.IsEmpty)
            {
                directDepth = checked((uint)(sourceIndex - targetIndex - 1));
                exit = candidate.Block is null;
            }
        }
        return new DispatcherTransitionPlan(successor, directDepth) { LeavesDispatcher = exit };
    }
}
