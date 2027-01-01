// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// What a dispatcher holds where it is laid out. In a protected block a part of the loop's dispatcher starts after another
// one, and without the loop's way back it doesn't come to the blocks before it: with them it would go on where they leave
// for. It has every block of the loop that it comes to, by the edges that made the loop: code outside that led back to one
// would be laid out with a dispatcher of its own, and that with another. A protected block in the loop may also leave for
// code outside, a return say. One dispatcher takes all its ways on: another one after it couldn't go back to the loop's
// blocks.
internal sealed class DispatcherCodeFinder : IDispatcherCodeFinder
{
    public ImmutableHashSet<int> Find(ControlFlowStructuringState state, ImmutableHashSet<int> dispatcher, int entry, int? stop,
        ImmutableHashSet<int> allowed)
    {
        ArgumentNullException.ThrowIfNull(state);
        ArgumentNullException.ThrowIfNull(dispatcher);
        ArgumentNullException.ThrowIfNull(allowed);
        var reached = ImmutableHashSet.CreateBuilder<int>();
        var pending = new Stack<int>([entry]);
        while (pending.TryPop(out var block))
        {
            if (!reached.Add(block)) continue;
            foreach (var next in state.ContinuationGraph.Successors[block].Where(dispatcher.Contains)) pending.Push(next);
        }
        var waysOn = reached
            .Where(state.ExceptionGroupsByEntry.ContainsKey)
            .SelectMany(block => state.ExceptionGroupsByEntry[block].NormalContinuations)
            .Select(continuation => state.Graph.GetBlockAtOffset(continuation.TargetOffset).Index)
            .Where(target => target != stop && allowed.Contains(target));
        reached.UnionWith([.. waysOn]);
        return reached.ToImmutable();
    }
}
