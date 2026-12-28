// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// Two paths may each make an object of a class and leave it in one local, or the second be made from the first, as a query's
// Take is of what its Skip gave. Each local's first allocation stands for the others that reach it.
internal sealed class AllocationGrouper(IObjectLocalFinder locals) : IAllocationGrouper
{
    private readonly IObjectLocalFinder _locals = locals ?? throw new ArgumentNullException(nameof(locals));

    public IReadOnlyList<ImmutableArray<ReplaceableAllocation>> Group(
        ObjectReplacementMethod method, IReadOnlyList<ReplaceableAllocation> allocations)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(allocations);
        var alone = allocations.GroupBy(static allocation => allocation.Type).Where(static ofOneClass => ofOneClass.Count() == 1)
            .Select(static ofOneClass => ofOneClass.Key).ToHashSet();
        var first = Enumerable.Range(0, allocations.Count).ToArray();
        var holders = new Dictionary<(CliTypeIdentity Type, int Local), int>();
        for (var index = 0; index < allocations.Count; index++)
        {
            var allocation = allocations[index];
            if (alone.Contains(allocation.Type)) continue;
            foreach (var local in _locals.Find(method, [allocation]))
            {
                if (holders.TryAdd((allocation.Type, local), index)) continue;
                var (one, other) = (FirstOf(holders[(allocation.Type, local)]), FirstOf(index));
                first[Math.Max(one, other)] = Math.Min(one, other);
            }
        }

        return [.. Enumerable.Range(0, allocations.Count).GroupBy(FirstOf).Select(group => group.Select(index => allocations[index]).ToImmutableArray())];

        // Each step on the way is shortened, so later ones are few.
        int FirstOf(int index)
        {
            while (first[index] != index) index = first[index] = first[first[index]];
            return index;
        }
    }
}
