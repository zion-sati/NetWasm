// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.ControlFlow;

// The blocks that start within a range of offsets, a protected block's or a handler's. A graph's blocks are in offset
// order (CilControlFlowGraphBuilder makes one per leader, in order, and numbers them so), so the blocks in a range are
// a run of indices a binary search finds: a scan of every block for each range made a method with N protected blocks
// cost N squared.
internal static class BlocksStarting
{
    // The indices of the blocks that start at or after start and before end.
    internal static ImmutableHashSet<int> Between(ControlFlowGraph graph, int start, int end)
    {
        var blocks = graph.Blocks;
        var low = 0;
        var high = blocks.Length;
        while (low < high)
        {
            var middle = low + ((high - low) >> 1);
            if (blocks[middle].StartOffset < start) low = middle + 1;
            else high = middle;
        }
        var found = ImmutableHashSet.CreateBuilder<int>();
        for (var index = low; index < blocks.Length && blocks[index].StartOffset < end; index++) found.Add(blocks[index].Index);
        return found.ToImmutable();
    }

    // The blocks among those that the entry reaches by any edge (normal, exceptional or through a finally) without
    // leaving them: every block that structuring from the entry can meet, and an edge from one of them leads into the
    // range exactly when it leads to one of them. Listing the whole range instead cost each of a row of protected
    // blocks' continuations, which run to the method's end, a walk over the rest of the method.
    internal static ImmutableHashSet<int> ReachedBetween(ControlFlowGraph graph, int entry, int start, int end)
    {
        var found = ImmutableHashSet.CreateBuilder<int>();
        var pending = new Stack<int>();
        if (Within(entry)) pending.Push(entry);
        while (pending.TryPop(out var block))
        {
            if (!found.Add(block)) continue;
            Follow(graph.Successors[block]);
            Follow(graph.ExceptionalSuccessors[block]);
            Follow(graph.FinallySuccessors[block]);
        }
        return found.ToImmutable();

        bool Within(int block) => graph.GetBlock(block).StartOffset >= start && graph.GetBlock(block).StartOffset < end;

        void Follow(ImmutableArray<int> successors)
        {
            foreach (var successor in successors)
            {
                if (Within(successor) && !found.Contains(successor)) pending.Push(successor);
            }
        }
    }
}
