// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.GuardedDivisors;

using Slot = (bool Argument, int Index);

// Each range marks the blocks it starts and ends at in offset order, and one sweep adds the marks up, so nested ranges cost
// no more than their ends.
internal sealed class HandlerBlockFinder : IHandlerBlockFinder
{
    public HashSet<int> Find(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var handlers = new HashSet<int>();
        var regions = graph.MethodBody.ExceptionRegions;
        if (regions.IsEmpty) return handlers;
        var starts = new int[graph.Blocks.Length];
        var blocks = new int[graph.Blocks.Length];
        for (var index = 0; index < starts.Length; index++) (starts[index], blocks[index]) = (graph.Blocks[index].StartOffset, graph.Blocks[index].Index);
        Array.Sort(starts, blocks);
        var marks = new int[starts.Length + 1];
        foreach (var region in regions)
        {
            Mark(region.HandlerOffset, region.HandlerOffset + region.HandlerLength);
            if (region.FilterOffset is int filter) Mark(filter, region.HandlerOffset);
        }
        var depth = 0;
        for (var index = 0; index < starts.Length; index++)
        {
            depth += marks[index];
            if (depth > 0) handlers.Add(blocks[index]);
        }
        return handlers;
        void Mark(int start, int end)
        {
            marks[Position(start)]++;
            marks[Position(end)]--;
        }
        int Position(int offset)
        {
            var index = Array.BinarySearch(starts, offset);
            return index < 0 ? ~index : index;
        }
    }
}
