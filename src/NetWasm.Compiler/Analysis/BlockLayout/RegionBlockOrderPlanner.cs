// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.BlockLayout;

// The planned order with each exception region in one piece, where the first of its blocks was planned. Inside a protected
// block or a handler the planned order holds too, but for its first block, which it is entered through. Code nothing
// reaches goes, inside a region too.
internal sealed class RegionBlockOrderPlanner(IBlockOrderPlanner orders, IRegionTreeReader regions) : IBlockOrderPlanner
{
    private readonly IBlockOrderPlanner _orders = orders ?? throw new ArgumentNullException(nameof(orders));
    private readonly IRegionTreeReader _regions = regions ?? throw new ArgumentNullException(nameof(regions));

    public ImmutableArray<int>? Plan(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (_orders.Plan(graph) is not { } planned) return null;
        if (graph.MethodBody.ExceptionRegions.IsEmpty) return planned;
        var places = new int[graph.Blocks.Length];
        Array.Fill(places, int.MaxValue);
        for (var place = 0; place < planned.Length; place++) places[planned[place]] = place;
        return [.. Ordered(_regions.Read(graph), places).Blocks.Where(graph.ReachableBlocks.Contains)];
    }

    private static Piece Ordered(BlockRange range, int[] places)
    {
        var pieces = new List<Piece>();
        var regions = range.Regions.ToDictionary(static region => region.First);
        for (var block = range.First; block <= range.Last; block++)
        {
            if (!regions.TryGetValue(block, out var region))
            {
                pieces.Add(new(places[block], [block]));
                continue;
            }
            pieces.Add(Kept(region, places));
            block = region.Last;
        }
        return Joined([pieces[0], .. pieces.Skip(1).OrderBy(static piece => piece.Place)]);
    }

    private static Piece Kept(RegionSpan region, int[] places)
    {
        var pieces = new List<Piece>();
        var parts = region.Parts.ToDictionary(static part => part.First);
        for (var block = region.First; block <= region.Last; block++)
        {
            if (!parts.TryGetValue(block, out var part))
            {
                pieces.Add(new(places[block], [block]));
                continue;
            }
            pieces.Add(Ordered(part, places));
            block = part.Last;
        }
        return Joined(pieces);
    }

    private static Piece Joined(IReadOnlyList<Piece> pieces) =>
        new(pieces.Min(static piece => piece.Place), [.. pieces.SelectMany(static piece => piece.Blocks)]);

    // Blocks in their final order, and where the first of them was planned.
    private readonly record struct Piece(int Place, ImmutableArray<int> Blocks);
}
