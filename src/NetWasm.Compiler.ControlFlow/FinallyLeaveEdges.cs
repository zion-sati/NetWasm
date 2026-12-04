// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow;

// The edges a leave takes through the finally handlers it runs, which a graph's normal edges skip: a leave's edge goes
// straight to its target and an endfinally has none. The block a leave ends goes on to the first finally the leave
// exits, each block of that finally ending in its endfinally to the next finally the leave exits, and the last one's to
// the leave's target. A finally whose protected block holds nothing that may raise is entered by these edges alone,
// and what a finally stores reaches its leaves' targets through them. A finally that several leaves run goes on to each
// of their next steps. Tries are found around each block by a sweep in offset order, so a leave costs the tries it
// exits and a block the handlers it is nested in.
internal static class FinallyLeaveEdges
{
    internal static (ImmutableArray<int>[] Successors, ImmutableArray<int>[] Predecessors) Build(
        CilMethodBody body, ImmutableArray<BasicBlock> blocks, IReadOnlyDictionary<int, BasicBlock> blockAtOffset)
    {
        ArgumentNullException.ThrowIfNull(body);
        var successors = new HashSet<int>?[blocks.Length];
        var finallies = body.ExceptionRegions.Where(static region => region.Kind == CilExceptionRegionKind.Finally).ToArray();
        if (finallies.Length > 0)
        {
            var ordered = blocks.OrderBy(static block => block.StartOffset).ToArray();
            var ends = FinallyEnds(body, ordered);
            // Finally tries by start, outer before inner where two start together, kept open as a stack while blocks
            // inside them are met: properly nested, so the top is the innermost.
            var byStart = finallies.OrderBy(static region => region.TryOffset).ThenByDescending(static region => region.TryLength).ToArray();
            var open = new List<CilExceptionRegion>();
            var next = 0;
            foreach (var block in ordered)
            {
                while (open.Count > 0 && open[^1].TryOffset + open[^1].TryLength <= block.StartOffset) open.RemoveAt(open.Count - 1);
                while (next < byStart.Length && byStart[next].TryOffset <= block.StartOffset) open.Add(byStart[next++]);
                if (block.Terminator is not { Operation: CilOperation.Leave, Operand: CilOperand.BranchTarget leave }) continue;
                int[] from = [block.Index];
                var exited = false;
                for (var index = open.Count - 1; index >= 0; index--)
                {
                    var region = open[index];
                    // A leave exits the tries around it that do not hold its target, the innermost first; one that holds
                    // the target holds it in every try around that one too.
                    if (leave.Offset >= region.TryOffset && leave.Offset < region.TryOffset + region.TryLength) break;
                    var handler = blockAtOffset[region.HandlerOffset].Index;
                    foreach (var source in from) Add(successors, source, handler);
                    from = ends.TryGetValue(region.HandlerOffset, out var finallyEnds) ? finallyEnds : [];
                    exited = true;
                }
                // A leave that exits no finally is the normal edge to its target alone.
                if (!exited) continue;
                var target = blockAtOffset[leave.Offset].Index;
                foreach (var source in from) Add(successors, source, target);
            }
        }
        var result = new ImmutableArray<int>[blocks.Length];
        var predecessors = new List<int>?[blocks.Length];
        for (var block = 0; block < blocks.Length; block++)
        {
            result[block] = successors[block] is { } targets ? [.. targets.Order()] : [];
            foreach (var target in result[block]) (predecessors[target] ??= []).Add(block);
        }
        var inverse = new ImmutableArray<int>[blocks.Length];
        for (var block = 0; block < blocks.Length; block++) inverse[block] = predecessors[block] is { } sources ? [.. sources] : [];
        return (result, inverse);
    }

    // Each finally handler's blocks that end in its own endfinally (not a nested handler's), by the handler's offset.
    private static Dictionary<int, int[]> FinallyEnds(CilMethodBody body, BasicBlock[] ordered)
    {
        var handlers = body.ExceptionRegions
            .Where(static region => region.Kind is CilExceptionRegionKind.Finally or CilExceptionRegionKind.Fault)
            .Select(static region => (region.Kind, Start: region.HandlerOffset, End: region.HandlerOffset + region.HandlerLength))
            .OrderBy(static handler => handler.Start).ThenByDescending(static handler => handler.End)
            .ToArray();
        var ends = new Dictionary<int, List<int>>();
        var open = new List<(CilExceptionRegionKind Kind, int Start, int End)>();
        var next = 0;
        foreach (var block in ordered)
        {
            while (open.Count > 0 && open[^1].End <= block.StartOffset) open.RemoveAt(open.Count - 1);
            while (next < handlers.Length && handlers[next].Start <= block.StartOffset) open.Add(handlers[next++]);
            if (block.Terminator.Operation != CilOperation.EndFinally || open.Count == 0 ||
                open[^1].Kind != CilExceptionRegionKind.Finally)
            {
                continue;
            }
            if (!ends.TryGetValue(open[^1].Start, out var list)) ends.Add(open[^1].Start, list = []);
            list.Add(block.Index);
        }
        return ends.ToDictionary(static pair => pair.Key, static pair => pair.Value.ToArray());
    }

    private static void Add(HashSet<int>?[] successors, int source, int target) => (successors[source] ??= []).Add(target);
}
