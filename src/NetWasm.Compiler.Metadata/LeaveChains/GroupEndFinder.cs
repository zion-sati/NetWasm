// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal sealed class GroupEndFinder : IGroupEndFinder
{
    public IReadOnlyDictionary<ScopeRange, int> Find(ImmutableArray<CilExceptionRegion> regions)
    {
        var tryEnds = new Dictionary<ScopeRange, int>();
        foreach (var region in regions)
        {
            var key = new ScopeRange(region.TryOffset, region.TryOffset + region.TryLength);
            tryEnds[key] = Math.Max(tryEnds.GetValueOrDefault(key), region.HandlerOffset + region.HandlerLength);
        }
        var ends = new Dictionary<ScopeRange, int>(tryEnds);
        foreach (var region in regions)
        {
            var handler = new ScopeRange(region.HandlerOffset, region.HandlerOffset + region.HandlerLength);
            var end = tryEnds[new ScopeRange(region.TryOffset, region.TryOffset + region.TryLength)];
            ends[handler] = Math.Max(ends.GetValueOrDefault(handler), end);
        }
        return ends;
    }
}
