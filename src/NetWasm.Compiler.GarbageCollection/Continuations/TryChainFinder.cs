// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.Continuations;

// One sweep over the origins in offset order, with the tries open there: the cost is the origins and regions times their
// nesting, not every region for every origin.
internal sealed class TryChainFinder : ITryChainFinder
{
    public IReadOnlyDictionary<int, int[]> Find(ImmutableArray<CilExceptionRegion> regions, IReadOnlySet<int> origins)
    {
        ArgumentNullException.ThrowIfNull(origins);
        var byStart = Enumerable.Range(0, regions.Length).OrderBy(index => regions[index].TryOffset).ToArray();
        var open = new List<int>();
        var next = 0;
        var chains = new Dictionary<int, int[]>(origins.Count);
        foreach (var origin in origins.Order())
        {
            while (next < byStart.Length && regions[byStart[next]].TryOffset <= origin) open.Add(byStart[next++]);
            open.RemoveAll(index => regions[index].TryOffset + regions[index].TryLength <= origin);
            // The open tries start at or before the origin and end after it: each holds it.
            chains[origin] =
            [
                .. open.OrderBy(index => regions[index].TryLength)
                    .ThenByDescending(index => regions[index].TryOffset)
                    .ThenBy(index => index),
            ];
        }
        return chains;
    }
}
