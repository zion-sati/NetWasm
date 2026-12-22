// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal sealed class ChainedRegionRemapper : IChainedRegionRemapper
{
    public ImmutableArray<CilExceptionRegion> Remap(ImmutableArray<CilExceptionRegion> regions, ChainPlan plan, LeavePlacement placement)
    {
        var ranges = plan.Scopes.Ranges;
        var depths = plan.Scopes.Depths;
        int End(int offset, int scopeDepth)
        {
            if (!placement.AddedAt.TryGetValue(offset, out var keys)) return placement.Starts[offset];
            return placement.AddedBases[offset] + keys.Count(key => depths[key.Scope] >= scopeDepth);
        }
        var scopeDepths = new Dictionary<ScopeRange, int>(ranges.Length);
        for (var scope = 0; scope < ranges.Length; scope++) scopeDepths[ranges[scope]] = depths[scope];
        return regions.Select(region =>
        {
            var tryEnd = region.TryOffset + region.TryLength;
            var handlerEnd = region.HandlerOffset + region.HandlerLength;
            var tryStart = placement.Starts[region.TryOffset];
            var handlerStart = placement.Starts[region.HandlerOffset];
            return region with
            {
                TryOffset = tryStart,
                TryLength = End(tryEnd, scopeDepths[new ScopeRange(region.TryOffset, tryEnd)]) - tryStart,
                HandlerOffset = handlerStart,
                HandlerLength = End(handlerEnd, scopeDepths[new ScopeRange(region.HandlerOffset, handlerEnd)]) - handlerStart,
                FilterOffset = region.FilterOffset is int filter ? placement.Starts[filter] : null,
            };
        }).ToImmutableArray();
    }
}
