// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

// What a copy throws must reach the same handlers, so it goes where its block's own protected block, filter or handler has
// code that is in none within it: the last such block. A protected block that ends with the handler of one in it has other
// blocks after that code. Not after a block that falls into a protected one, which nothing may come between.
internal sealed class CopyPlaceFinder : ICopyPlaceFinder
{
    public ImmutableArray<int?> Find(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var parts = Parts(graph);
        var entered = graph.MethodBody.ExceptionRegions.Select(region => graph.GetBlockAtOffset(region.TryOffset).Index).ToHashSet();
        var places = new int?[parts.Length];
        var last = new Dictionary<(int Start, int End), int>();
        for (var block = parts.Length - 1; block >= 0; block--)
        {
            if (parts[block] is not { } part) continue;
            if (!entered.Contains(block + 1) || !graph.Successors[block].Contains(block + 1)) last.TryAdd(part, block);
            // The one that falls in may be the only one, and stays where it is.
            places[block] = last.GetValueOrDefault(part, block);
        }
        return ImmutableArray.Create(places);
    }

    // The innermost part of a region each block is in: regions with one protected block share it.
    private static (int Start, int End)?[] Parts(ControlFlowGraph graph)
    {
        var parts = new (int Start, int End)?[graph.Blocks.Length];
        foreach (var part in graph.MethodBody.ExceptionRegions.SelectMany(Of).OrderByDescending(static part => part.End - part.Start))
        {
            for (var block = graph.GetBlockAtOffset(part.Start).Index; block < parts.Length && graph.Blocks[block].StartOffset < part.End; block++)
            {
                parts[block] = part;
            }
        }
        return parts;
    }

    private static IEnumerable<(int Start, int End)> Of(CilExceptionRegion region)
    {
        yield return (region.TryOffset, region.TryOffset + region.TryLength);
        yield return (region.HandlerOffset, region.HandlerOffset + region.HandlerLength);
        if (region.FilterOffset is { } filter) yield return (filter, region.HandlerOffset);
    }
}
