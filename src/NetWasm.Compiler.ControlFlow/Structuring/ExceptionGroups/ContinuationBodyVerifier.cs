// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// The join comes after the group, in the code the group is in. It isn't inside a cycle that the continuations enter on their
// way to it: the code from the join on would go back into blocks laid out with them. And code laid out with them that comes
// after the join leads to it, or ends there with the method or by going on with the loop, or isn't reached from the join:
// otherwise it is code after the join too, reached past it, and would be laid out for both.
internal sealed class ContinuationBodyVerifier : IContinuationBodyVerifier
{
    public bool Verify(ExceptionGroupInputs inputs, ExceptionGroupSource group, RunningContinuations running, int join)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(group);
        ArgumentNullException.ThrowIfNull(running);
        var state = inputs.State;
        var graph = state.Graph;
        var offset = graph.GetBlock(join).StartOffset;
        if (offset < group.Extent || offset >= running.End) return false;
        var blocks = BlocksStarting.ReachedBetween(graph, running.Entries, running.Start, running.End, running.Stops.Add(join));
        if (IsInACycleOf(state, blocks, graph.GetBlockAtOffset(group.TryOffset).Index, join)) return false;
        var leading = LeadingTo(graph, blocks, join);
        var past = blocks.Where(block => graph.GetBlock(block).StartOffset >= offset &&
            !leading.Contains(block) &&
            !graph.Successors[block].All(running.Stops.Contains)).ToArray();
        return past.Length == 0 ||
            !BlocksStarting.ReachedBetween(graph, [join], running.Start, running.End, running.Stops).Overlaps(past);
    }

    // A cycle around the group too is the loop the continuations are in. A loop is entered at its header, so the continuations
    // have that of each loop they enter.
    private static bool IsInACycleOf(ControlFlowStructuringState state, ImmutableHashSet<int> blocks, int group, int join) =>
        blocks.Any(block => state.LoopsByHeader.TryGetValue(block, out var loop) &&
            loop.Component.Contains(join) && !loop.Component.Contains(group)) ||
        state.DispatchersByNode.TryGetValue(join, out var dispatcher) && !dispatcher.Contains(group) && dispatcher.Overlaps(blocks);

    private static HashSet<int> LeadingTo(ControlFlowGraph graph, ImmutableHashSet<int> blocks, int join)
    {
        var leading = new HashSet<int>();
        var pending = new Stack<int>([join]);
        while (pending.TryPop(out var block))
        {
            foreach (var before in graph.Predecessors[block])
            {
                if (blocks.Contains(before) && leading.Add(before)) pending.Push(before);
            }
        }
        return leading;
    }
}
