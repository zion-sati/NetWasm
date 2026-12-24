// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// A region is one row of instructions, and control enters its protected block only by falling into it: that keeps the
// blocks of its protected code, its filter and its handler in place, and the one that falls into the protected block.
internal sealed class RegionBoundBlockFinder : IRegionBoundBlockFinder
{
    public ImmutableArray<bool> Find(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var bound = new bool[graph.Blocks.Length];
        foreach (var region in graph.MethodBody.ExceptionRegions)
        {
            Bind(graph, bound, region.TryOffset, region.TryOffset + region.TryLength);
            Bind(graph, bound, region.FilterOffset ?? region.HandlerOffset, region.HandlerOffset + region.HandlerLength);
            var start = graph.GetBlockAtOffset(region.TryOffset).Index;
            if (start > 0 && graph.Successors[start - 1].Contains(start)) bound[start - 1] = true;
        }
        return ImmutableArray.Create(bound);
    }

    private static void Bind(ControlFlowGraph graph, bool[] bound, int start, int end)
    {
        for (var block = graph.GetBlockAtOffset(start).Index; block < bound.Length && graph.Blocks[block].StartOffset < end; block++)
        {
            bound[block] = true;
        }
    }
}
