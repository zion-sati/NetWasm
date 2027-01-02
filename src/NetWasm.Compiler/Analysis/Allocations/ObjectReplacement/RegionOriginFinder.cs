// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// What the local holds changes only at the stores, so the points to ask about are where each block enters the region and
// after each store in it; not after the region's last instruction, from where control has left it.
internal sealed class RegionOriginFinder(ILocalOriginFinder origins) : IRegionOriginFinder
{
    private readonly ILocalOriginFinder _origins = origins ?? throw new ArgumentNullException(nameof(origins));

    public ImmutableArray<LocalOrigin?> Find(
        ObjectReplacementMethod method, IReadOnlyDictionary<int, ObjectStores> stores, CilExceptionRegion region, int local)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(stores);
        ArgumentNullException.ThrowIfNull(region);
        var first = method.Indices[region.TryOffset];
        var last = (method.Indices.TryGetValue(region.TryOffset + region.TryLength, out var end) ? end : method.Blocks.Length) - 1;
        var found = ImmutableArray.CreateBuilder<LocalOrigin?>();
        for (var block = method.Blocks[first]; block <= method.Blocks[last]; block++)
        {
            var start = method.Graph.GetBlock(block).StartOffset;
            if (!method.EntryStacks.ContainsKey(start)) continue;
            found.Add(_origins.Find(stores, block, Math.Max(first, method.Indices[start]), local));
            found.AddRange(stores.GetValueOrDefault(block, ObjectStores.None).Indices
                .Where(store => store >= first && store < last)
                .Select(store => _origins.Find(stores, block, store + 1, local)));
        }

        return found.ToImmutable();
    }
}
