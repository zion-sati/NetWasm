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

    // Each range is listed after the one it is inside, and going back every range finds those inside it in order: a call per level
    // would need as deep a stack as the regions nest.
    private static Piece Ordered(BlockRange method, int[] places)
    {
        var ranges = new List<BlockRange> { method };
        var inside = new List<int>();
        for (var at = 0; at < ranges.Count; at++)
        {
            inside.Add(ranges.Count);
            ranges.AddRange(ranges[at].Regions.SelectMany(static region => region.Parts));
        }

        var ordered = new Piece[ranges.Count];
        for (var at = ranges.Count - 1; at >= 0; at--) ordered[at] = Ordered(ranges[at], places, ordered.AsSpan(inside[at]));
        return ordered[0];
    }

    private static Piece Ordered(BlockRange range, int[] places, ReadOnlySpan<Piece> parts)
    {
        var pieces = new List<Piece>();
        var block = range.First;
        foreach (var region in range.Regions)
        {
            while (block < region.First) pieces.Add(Alone(block++, places));
            pieces.Add(Kept(region, places, parts));
            parts = parts[region.Parts.Length..];
            block = region.Last + 1;
        }
        while (block <= range.Last) pieces.Add(Alone(block++, places));
        return Joined([pieces[0], .. pieces.Skip(1).OrderBy(static piece => piece.Place)]);
    }

    // A region ends with the last of its parts.
    private static Piece Kept(RegionSpan region, int[] places, ReadOnlySpan<Piece> parts)
    {
        var pieces = new List<Piece>();
        var block = region.First;
        foreach (var (at, part) in region.Parts.Index())
        {
            while (block < part.First) pieces.Add(Alone(block++, places));
            pieces.Add(parts[at]);
            block = part.Last + 1;
        }
        return Joined(pieces);
    }

    private static Piece Alone(int block, int[] places) => new(places[block], [block]);

    private static Piece Joined(IReadOnlyList<Piece> pieces) =>
        new(pieces.Min(static piece => piece.Place), [.. pieces.SelectMany(static piece => piece.Blocks)]);

    // Blocks in their final order, and where the first of them was planned.
    private readonly record struct Piece(int Place, ImmutableArray<int> Blocks);
}
