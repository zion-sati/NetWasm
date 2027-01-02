// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading.Entries;

internal sealed class SplitRegionReader : ISplitRegionReader
{
    public ImmutableArray<CilExceptionRegion> Read(LabeledCode code, RegionSplit split)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(split);
        return [.. split.Graph.MethodBody.ExceptionRegions.SelectMany(region => ReferenceEquals(region, split.Region) ? Parts(code, split) : Kept(code, split, region))];
    }

    // The last protected part has the region's own handler. With none that handler goes, and the regions in it do too.
    private static IEnumerable<CilExceptionRegion> Kept(LabeledCode code, RegionSplit split, CilExceptionRegion region) =>
        InHandler(split, region) && !split.Parts.Any(static part => part.IsProtected) ? [] : [Moved(code, split, region, handlerOf: null)];

    private static IEnumerable<CilExceptionRegion> Parts(LabeledCode code, RegionSplit split)
    {
        var region = split.Region;
        int[] parts = [.. Enumerable.Range(0, split.Parts.Length).Where(part => split.Parts[part].IsProtected)];
        foreach (var part in parts)
        {
            int? copy = part == parts[^1] ? null : part;
            if (copy is not null)
            {
                foreach (var inner in split.Graph.MethodBody.ExceptionRegions.Where(inner => InHandler(split, inner))) yield return Moved(code, split, inner, copy);
            }
            var start = code.Starts[new CodeLabel.Block(split.Parts[part].Entry)];
            var (handler, handlerLength) = Span(code, split, region.HandlerOffset, region.HandlerLength, copy);
            yield return region with
            {
                TryOffset = start,
                TryLength = code.Ends[new CodeLabel.Landing(part)] - start,
                HandlerOffset = handler,
                HandlerLength = handlerLength,
            };
        }
    }

    private static CilExceptionRegion Moved(LabeledCode code, RegionSplit split, CilExceptionRegion region, int? handlerOf)
    {
        var (start, length) = Span(code, split, region.TryOffset, region.TryLength, handlerOf);
        var (handler, handlerLength) = Span(code, split, region.HandlerOffset, region.HandlerLength, handlerOf);
        return region with
        {
            TryOffset = start,
            TryLength = length,
            HandlerOffset = handler,
            HandlerLength = handlerLength,
            FilterOffset = region.FilterOffset is { } filter ? code.Starts[new CodeLabel.Block(BlockAt(split, filter), handlerOf)] : null,
        };
    }

    private static (int Start, int Length) Span(LabeledCode code, RegionSplit split, int start, int length, int? handlerOf)
    {
        var first = code.Starts[new CodeLabel.Block(BlockAt(split, start), handlerOf)];
        var end = start + length;
        var after = end == split.Graph.Blocks[^1].Terminator.NextOffset ? split.Graph.Blocks.Length : BlockAt(split, end);
        // Around the split everything written for it is inside, so the range ends where the code after it starts.
        var last = !Holds(start, length, split.Region.TryOffset) ? code.Ends[new CodeLabel.Block(after - 1, handlerOf)]
            : after == split.Graph.Blocks.Length ? code.Instructions.Count
            : code.Starts[new CodeLabel.Block(after)];
        return (first, last - first);
    }

    private static bool InHandler(RegionSplit split, CilExceptionRegion region) => Holds(split.Region.HandlerOffset, split.Region.HandlerLength, region.TryOffset);

    private static bool Holds(int start, int length, int offset) => offset >= start && offset < start + length;

    private static int BlockAt(RegionSplit split, int offset) => split.Graph.GetBlockAtOffset(offset).Index;
}
