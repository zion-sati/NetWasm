// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.YoungObjects;

// The method's caller enters its first block with this young, and a block starts with it young when every block that leads
// to it ends with it young, which a block with a safepoint does not. With exception regions only the first block does, and
// only where no branch enters it again: a handler starts after what it handles may have collected, and a finally runs on a
// leave that the graph takes straight to its target.
internal sealed class YoungThisBlockFinder : IYoungThisBlockFinder
{
    public bool[]? Find(ManagedMethodBody method, IReadOnlyDictionary<int, SafepointRootMap> safepoints)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(safepoints);
        if (!method.Body.YoungThisAtEntry) return null;
        foreach (var instruction in method.Body.Instructions)
        {
            if (instruction.Operation is CilOperation.StoreArgument or CilOperation.LoadArgumentAddress &&
                ((CilOperand.Index)instruction.Operand).Value == 0) return null;
        }
        var graph = method.ControlFlow.Graph;
        var count = graph.Blocks.Length;
        if (!method.Body.ExceptionRegions.IsEmpty)
        {
            var entryOnly = new bool[count];
            entryOnly[graph.Entry.Index] = graph.Predecessors[graph.Entry.Index].IsEmpty;
            return entryOnly;
        }
        var predecessors = new List<int>[count];
        var collects = new bool[count];
        for (var block = 0; block < count; block++) predecessors[block] = [];
        for (var block = 0; block < count; block++)
        {
            foreach (var successor in graph.Successors[block]) predecessors[successor].Add(block);
            foreach (var instruction in graph.Blocks[block].Instructions)
            {
                if (safepoints.ContainsKey(instruction.Offset)) collects[block] = true;
            }
        }
        var young = new bool[count];
        Array.Fill(young, true);
        for (var changed = true; changed;)
        {
            changed = false;
            for (var block = 0; block < count; block++)
            {
                var value = (block == graph.Entry.Index || predecessors[block].Count != 0) &&
                    predecessors[block].TrueForAll(predecessor => young[predecessor] && !collects[predecessor]);
                if (value == young[block]) continue;
                young[block] = value;
                changed = true;
            }
        }
        return young;
    }
}
