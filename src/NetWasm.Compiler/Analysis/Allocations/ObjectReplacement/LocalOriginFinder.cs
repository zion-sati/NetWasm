// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// Back over the block's stores: an allocation makes its local's object the newest and every other one older, and a copy
// carries on with the local it reads. So the walk passes copies alone.
internal sealed class LocalOriginFinder : ILocalOriginFinder
{
    public LocalOrigin? Find(IReadOnlyDictionary<int, ObjectStores> stores, int block, int before, int local)
    {
        ArgumentNullException.ThrowIfNull(stores);
        var (indices, held) = stores.GetValueOrDefault(block, ObjectStores.None);
        var next = indices.BinarySearch(before);
        for (var index = (next < 0 ? ~next : next) - 1; index >= 0; index--)
        {
            var store = held[index];
            if (store.Allocation is { } allocation) return store.Local == local ? new(allocation, default) : null;
            if (store.Local == local) local = store.Source;
        }

        return new(null, new(block, local));
    }
}
