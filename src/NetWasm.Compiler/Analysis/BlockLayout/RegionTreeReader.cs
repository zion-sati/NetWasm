// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.BlockLayout;

internal sealed class RegionTreeReader : IRegionTreeReader
{
    public BlockRange Read(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        return Range(new(0, graph.Blocks.Length - 1), [.. graph.MethodBody.ExceptionRegions.Select(region => Parts(graph, region))]);
    }

    private static ImmutableArray<BlockSpan> Parts(ControlFlowGraph graph, CilExceptionRegion region)
    {
        var handler = Span(graph, region.HandlerOffset, region.HandlerLength);
        var parts = ImmutableArray.Create(Span(graph, region.TryOffset, region.TryLength), handler);
        return region.FilterOffset is { } filter ? parts.Add(new(graph.GetBlockAtOffset(filter).Index, handler.First - 1)) : parts;
    }

    private static BlockSpan Span(ControlFlowGraph graph, int offset, int length)
    {
        var end = offset + length;
        return new(graph.GetBlockAtOffset(offset).Index,
            (end == graph.Blocks[^1].Terminator.NextOffset ? graph.Blocks.Length : graph.GetBlockAtOffset(end).Index) - 1);
    }

    // The range with the regions given, each by its parts, all of which are inside it. Each range is listed after the one it is
    // inside, so going back builds one from those inside it: a call per level would need as deep a stack as the regions nest.
    private static BlockRange Range(BlockSpan range, List<ImmutableArray<BlockSpan>> regions)
    {
        var ranges = new List<(BlockSpan Span, List<ImmutableArray<BlockSpan>> Regions)> { (range, regions) };
        var groups = new List<ImmutableArray<(BlockSpan Span, int First, int Count)>>();
        for (var at = 0; at < ranges.Count; at++)
        {
            var found = ImmutableArray.CreateBuilder<(BlockSpan Span, int First, int Count)>();
            foreach (var (span, together) in Together(ranges[at].Span, ranges[at].Regions))
            {
                var first = ranges.Count;
                ranges.AddRange(Outermost(together));
                found.Add((span, first, ranges.Count - first));
            }
            groups.Add(found.ToImmutable());
        }

        var built = new BlockRange[ranges.Count];
        for (var at = ranges.Count - 1; at >= 0; at--)
        {
            built[at] = new(ranges[at].Span.First, ranges[at].Span.Last,
                [.. groups[at].Select(group => new RegionSpan(group.Span.First, group.Span.Last, [.. built.AsSpan(group.First, group.Count)]))]);
        }
        return built[0];
    }

    // The regions that stand together, in order.
    private static List<(BlockSpan Span, List<ImmutableArray<BlockSpan>> Regions)> Together(BlockSpan range, List<ImmutableArray<BlockSpan>> regions)
    {
        var spans = new List<(BlockSpan Span, List<ImmutableArray<BlockSpan>> Regions)>();
        foreach (var (span, parts) in regions.Select(parts => (Span: Around(range, parts), Parts: parts)).OrderBy(static region => region.Span.First))
        {
            if (spans.Count > 0 && spans[^1].Span.Last >= span.First)
            {
                var (before, together) = spans[^1];
                together.Add(parts);
                spans[^1] = (before with { Last = Math.Max(before.Last, span.Last) }, together);
            }
            else
            {
                spans.Add((span, [parts]));
            }
        }
        return spans;
    }

    // From the block before the region, where the range has one, to the region's last.
    private static BlockSpan Around(BlockSpan range, ImmutableArray<BlockSpan> parts) =>
        new(Math.Max(parts.Min(static part => part.First) - 1, range.First), parts.Max(static part => part.Last));

    // The regions' parts that are in no other, with the regions inside each.
    private static List<(BlockSpan Span, List<ImmutableArray<BlockSpan>> Regions)> Outermost(List<ImmutableArray<BlockSpan>> regions)
    {
        var parts = new List<(BlockSpan Span, List<ImmutableArray<BlockSpan>> Regions)>();
        foreach (var part in regions.SelectMany(static region => region).Distinct()
            .OrderBy(static part => part.First).ThenByDescending(static part => part.Last))
        {
            if (parts.Count == 0 || parts[^1].Span.Last < part.First) parts.Add((part, []));
        }
        // Both in order, so the part that holds a region's protected block is the last one that starts no later.
        var at = 0;
        foreach (var region in regions.OrderBy(static region => region[0].First))
        {
            while (at + 1 < parts.Count && parts[at + 1].Span.First <= region[0].First) at++;
            var (span, inside) = parts[at];
            if (region.All(inner => inner != span && inner.Last <= span.Last)) inside.Add(region);
        }
        return parts;
    }
}
