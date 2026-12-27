// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.BlockLayout;

internal sealed class RegionSpanFinder : IRegionSpanFinder
{
    public ImmutableArray<BlockSpan> Find(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var end = graph.Blocks[^1].Terminator.NextOffset;
        var regions = graph.MethodBody.ExceptionRegions
            .Select(region => new BlockSpan(
                Math.Max(graph.GetBlockAtOffset(Math.Min(region.TryOffset, region.HandlerOffset)).Index - 1, 0),
                BlockBefore(Math.Max(region.TryOffset + region.TryLength, region.HandlerOffset + region.HandlerLength))))
            .OrderBy(static span => span.First);
        var spans = new List<BlockSpan>();
        foreach (var region in regions)
        {
            if (spans.Count > 0 && spans[^1].Last >= region.First) spans[^1] = spans[^1] with { Last = Math.Max(spans[^1].Last, region.Last) };
            else spans.Add(region);
        }
        return [.. spans];

        int BlockBefore(int offset) => (offset == end ? graph.Blocks.Length : graph.GetBlockAtOffset(offset).Index) - 1;
    }
}
