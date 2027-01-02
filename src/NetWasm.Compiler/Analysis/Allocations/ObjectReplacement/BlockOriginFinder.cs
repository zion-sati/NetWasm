// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// The method starts with no object. A handler starts from what any point of its protected region holds. A filter and its
// handler both do: the handler runs after the filter, which ends without passing control on, so no edge reaches it. A
// block nothing reaches brings nothing.
internal sealed class BlockOriginFinder(ILocalOriginFinder origins, IRegionOriginFinder regions) : IBlockOriginFinder
{
    private readonly ILocalOriginFinder _origins = origins ?? throw new ArgumentNullException(nameof(origins));
    private readonly IRegionOriginFinder _regions = regions ?? throw new ArgumentNullException(nameof(regions));

    public ImmutableArray<LocalOrigin?> Find(
        ObjectReplacementMethod method, IReadOnlyDictionary<int, ObjectStores> stores, BlockLocal start)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(stores);
        if (start.Block == method.Graph.Entry.Index) return [null];
        return
        [
            .. method.Graph.Predecessors[start.Block]
                .Where(block => method.EntryStacks.ContainsKey(method.Graph.GetBlock(block).StartOffset))
                .Select(block => _origins.Find(stores, block, int.MaxValue, start.Local)),
            .. method.Handlers[method.Graph.GetBlock(start.Block).StartOffset]
                .SelectMany(region => _regions.Find(method, stores, region, start.Local)),
        ];
    }
}
