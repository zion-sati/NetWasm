// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.BlockLayout;

// The planned order with each exception region in one piece: its blocks stand together in the method's own order, where the
// first of them was planned. Code nothing reaches goes, inside a region too.
internal sealed class RegionBlockOrderPlanner(IBlockOrderPlanner orders, IRegionSpanFinder regions) : IBlockOrderPlanner
{
    private readonly IBlockOrderPlanner _orders = orders ?? throw new ArgumentNullException(nameof(orders));
    private readonly IRegionSpanFinder _regions = regions ?? throw new ArgumentNullException(nameof(regions));

    public ImmutableArray<int>? Plan(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (_orders.Plan(graph) is not { } planned) return null;
        var spans = _regions.Find(graph);
        if (spans.IsEmpty) return planned;
        var spanOf = new BlockSpan?[graph.Blocks.Length];
        foreach (var span in spans) spanOf.AsSpan(span.First, span.Last - span.First + 1).Fill(span);
        var order = ImmutableArray.CreateBuilder<int>(graph.Blocks.Length);
        var placed = new bool[graph.Blocks.Length];
        foreach (var block in planned)
        {
            if (placed[block]) continue;
            var (first, last) = spanOf[block] ?? new(block, block);
            order.AddRange(Enumerable.Range(first, last - first + 1).Where(graph.ReachableBlocks.Contains));
            placed.AsSpan(first, last - first + 1).Fill(true);
        }
        return order.ToImmutable();
    }
}
