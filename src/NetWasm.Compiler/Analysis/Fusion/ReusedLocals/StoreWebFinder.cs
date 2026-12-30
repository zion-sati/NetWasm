// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.ReusedLocals;

// Each store starts alone, and each load joins the ones it may read. A web is known by one of its stores, or by the start.
internal sealed class StoreWebFinder : IStoreWebFinder
{
    public IReadOnlyList<StoreWeb> Find(
        ImmutableArray<CilInstruction> instructions, LocalUses use, IReadOnlyDictionary<int, ImmutableArray<int>> reaching)
    {
        var joined = new Dictionary<int, int>();
        var loads = use.Loads.Where(load => reaching.GetValueOrDefault(instructions[load].Offset) is { IsDefaultOrEmpty: false }).ToArray();
        foreach (var load in loads)
        {
            var read = reaching[instructions[load].Offset];
            foreach (var store in read) joined[Named(joined, store)] = Named(joined, read[0]);
        }

        var byWeb = loads.ToLookup(load => Named(joined, reaching[instructions[load].Offset][0]));
        var start = Named(joined, ReachingStores.Entry);
        return [.. use.Stores.GroupBy(store => Named(joined, instructions[store].Offset))
            .Select(stores => new StoreWeb([.. stores], [.. byWeb[stores.Key]], stores.Key == start))];
    }

    // What the web is known by; the steps to it are shortened on the way.
    private static int Named(Dictionary<int, int> joined, int store)
    {
        while (joined.TryGetValue(store, out var next) && next != store)
        {
            if (joined.TryGetValue(next, out var further)) joined[store] = further;
            store = next;
        }

        return store;
    }
}
