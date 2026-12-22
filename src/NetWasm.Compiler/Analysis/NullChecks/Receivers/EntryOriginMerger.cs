// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.NullChecks.Receivers;

// What a block starts with on its stack: where its reachable predecessors all left
// as many values as it holds, each position's origin when they agree on it. A
// predecessor not yet visited, a handler or filter's first block and a block
// without an entry stack start unknown.
internal sealed class EntryOriginMerger : IEntryOriginMerger
{
    public List<ReceiverOrigin> Merge(
        ValidatedControlFlowGraph controlFlow,
        BasicBlock block,
        IReadOnlyDictionary<int, List<ReceiverOrigin>> exits)
    {
        var graph = controlFlow.Graph;
        if (!controlFlow.InstructionEntryStacks.TryGetValue(block.Instructions[0].Offset, out var stack) || stack.IsEmpty)
        {
            return [];
        }
        List<ReceiverOrigin>? meet = null;
        if (graph.ExceptionalPredecessors[block.Index].IsEmpty)
        {
            foreach (var predecessor in graph.Predecessors[block.Index].Where(graph.ReachableBlocks.Contains))
            {
                if (!exits.TryGetValue(predecessor, out var exit) || exit.Count != stack.Length)
                {
                    meet = null;
                    break;
                }
                if (meet is null)
                {
                    meet = [.. exit];
                    continue;
                }
                for (var index = 0; index < meet.Count; index++)
                {
                    if (meet[index] != exit[index]) meet[index] = ReceiverOrigin.Unknown;
                }
            }
        }
        return meet ?? [.. Enumerable.Repeat(ReceiverOrigin.Unknown, stack.Length)];
    }
}
