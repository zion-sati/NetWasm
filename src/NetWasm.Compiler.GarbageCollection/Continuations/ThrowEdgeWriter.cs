// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Continuations;

internal sealed class ThrowEdgeWriter(ICleanupRouter router) : IThrowEdgeWriter
{
    private readonly ICleanupRouter _router = router ?? throw new ArgumentNullException(nameof(router));

    public void Write(ExceptionFlow flow, BasicBlock block)
    {
        ArgumentNullException.ThrowIfNull(flow);
        ArgumentNullException.ThrowIfNull(block);
        var candidates = flow.Chains[block.StartOffset]
            .Where(index => flow.Regions[index].Kind is CilExceptionRegionKind.Catch or CilExceptionRegionKind.Filter)
            .ToArray();
        var suffix = _router.Route(flow, block.StartOffset, null, exceptionalExit: true);
        for (var position = candidates.Length - 1; position >= 0; position--)
        {
            var candidate = flow.Regions[candidates[position]];
            var accepted = _router.Route(flow, block.StartOffset, candidate.HandlerOffset, exceptionalExit: true);
            if (candidate.Kind == CilExceptionRegionKind.Catch)
            {
                // Matching is deliberately a may-flow choice: a catch may
                // match or search may continue to a later clause.
                suffix.UnionWith(accepted);
                continue;
            }
            foreach (var filterBlock in flow.FilterBlocks[candidates[position]])
            {
                // ECMA-335 I.12.4.2.7 forbids EH entries nested inside a
                // filter, so its endfilter always belongs to this clause.
                if (filterBlock.Terminator.Operation == CilOperation.EndFilter)
                {
                    flow.Normal[filterBlock.Index].UnionWith(accepted);
                    flow.Normal[filterBlock.Index].UnionWith(suffix);
                }
                if (flow.Throwing.Contains(filterBlock.Index))
                {
                    // A throwing filter is rejected, not accepted. Use the
                    // original throw's cleanup scope, not the filter offset.
                    flow.Exceptional[filterBlock.Index].UnionWith(suffix);
                }
            }
            suffix = [new(flow.Graph.GetBlockAtOffset(candidate.FilterOffset!.Value).Index, true)];
        }
        flow.Exceptional[block.Index].UnionWith(suffix);
    }
}
