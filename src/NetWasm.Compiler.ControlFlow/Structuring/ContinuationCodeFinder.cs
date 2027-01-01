// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// A protected block in that code goes on wherever its try or one of its catches leaves for. The graph's successors lead
// only to where the try does, so the blocks a catch goes on at are the group's own to name.
internal sealed class ContinuationCodeFinder : IContinuationCodeFinder
{
    public ImmutableHashSet<int> Find(ControlFlowStructuringState state, IEnumerable<int> entries, ImmutableHashSet<int> allowed)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(entries);
        ArgumentNullException.ThrowIfNull(allowed);
        var found = ImmutableHashSet.CreateBuilder<int>();
        var pending = new Stack<int>(entries);
        while (pending.TryPop(out var block))
        {
            if (!allowed.Contains(block) || !found.Add(block)) continue;
            foreach (var successor in state.Graph.Successors[block].Concat(WaysOn(state, block))) pending.Push(successor);
        }
        return found.ToImmutable();
    }

    private static IEnumerable<int> WaysOn(ControlFlowStructuringState state, int block) =>
        state.ExceptionGroupsByEntry.TryGetValue(block, out var group)
            ? group.NormalContinuations.Select(continuation => state.Graph.GetBlockAtOffset(continuation.TargetOffset).Index)
            : [];
}
