// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Continuations;

internal sealed class CleanupRouter : ICleanupRouter
{
    public HashSet<StackStorageFlowEdge> Route(ExceptionFlow flow, int origin, int? target, bool exceptionalExit)
    {
        ArgumentNullException.ThrowIfNull(flow);
        var cleanup = flow.CleanupChains[origin]
            .Where(index =>
            {
                var region = flow.Regions[index];
                // A finally/fault cannot share its try range with catch
                // or filter clauses. Nested handlers are inside this try.
                return (region.Kind == CilExceptionRegionKind.Finally || exceptionalExit) &&
                    (target is null || !InTry(region, target.Value));
            })
            .ToArray();
        var next = target is { } destination ? new HashSet<StackStorageFlowEdge> { Edge(flow, destination) } : [];
        for (var position = cleanup.Length - 1; position >= 0; position--)
        {
            foreach (var end in flow.CleanupEnds[cleanup[position]]) flow.Normal[end.Index].UnionWith(next);
            next = [Edge(flow, flow.Regions[cleanup[position]].HandlerOffset)];
        }
        return next;
    }

    private static StackStorageFlowEdge Edge(ExceptionFlow flow, int offset) => new(flow.Graph.GetBlockAtOffset(offset).Index, true);

    private static bool InTry(CilExceptionRegion region, int offset) =>
        offset >= region.TryOffset && offset < region.TryOffset + region.TryLength;
}
