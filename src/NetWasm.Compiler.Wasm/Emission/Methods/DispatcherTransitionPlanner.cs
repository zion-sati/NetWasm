// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.Wasm.Emission.Methods;

// How a case of the branch table reaches the target it transitions to: by a branch straight to the case below it, and
// otherwise by dispatching again.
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

        if (!indices.TryGetValue(successor.Value, out var targetIndex) || targetIndex >= sourceIndex)
        {
            return new DispatcherTransitionPlan(successor, null);
        }
        return new DispatcherTransitionPlan(successor, checked((uint)(sourceIndex - targetIndex - 1)))
        {
            EntersExit = candidates[targetIndex].Block is null,
        };
    }
}
