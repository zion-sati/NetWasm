// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring.ExceptionGroups;

// One sweep over the groups in try order with the scopes open there, which are nested in valid IL: the groups' nesting depth
// per group, not every group per group.
internal sealed class ExceptionGroupParentFinder : IExceptionGroupParentFinder
{
    public IReadOnlyDictionary<ExceptionGroupSource, ExceptionGroupSource> Find(IReadOnlyList<ExceptionGroupSource> groups)
    {
        var byStart = Scopes(groups);
        var parents = new Dictionary<ExceptionGroupSource, ExceptionGroupSource>();
        var open = new List<(int Start, int End, int Owner)>();
        var next = 0;
        foreach (var child in Enumerable.Range(0, groups.Count).OrderBy(index => groups[index].TryOffset))
        {
            var start = groups[child].TryOffset;
            var extent = groups[child].Extent;
            while (next < byStart.Length && byStart[next].Start <= start) open.Add(byStart[next++]);
            open.RemoveAll(scope => scope.End < start);
            var best = -1;
            var bestLength = 0;
            foreach (var scope in open)
            {
                if (scope.Owner == child || scope.End < extent) continue;
                var length = scope.End - scope.Start;
                // Scopes of one length that hold the child are one range (regions nest), met in the groups' order.
                if (best < 0 || length < bestLength)
                {
                    best = scope.Owner;
                    bestLength = length;
                }
            }
            if (best >= 0) parents.Add(groups[child], groups[best]);
        }
        return parents;
    }

    // Every group's scopes by where they start, those that start together in the groups' order.
    private static (int Start, int End, int Owner)[] Scopes(IReadOnlyList<ExceptionGroupSource> groups)
    {
        var scopes = new List<(int Start, int End, int Owner)>();
        for (var owner = 0; owner < groups.Count; owner++)
        {
            var group = groups[owner];
            scopes.Add((group.TryOffset, group.TryEnd, owner));
            foreach (var region in group.Regions)
            {
                if (region.FilterOffset is int filter) scopes.Add((filter, region.HandlerOffset, owner));
                scopes.Add((region.HandlerOffset, checked(region.HandlerOffset + region.HandlerLength), owner));
            }
        }
        return [.. scopes.OrderBy(scope => scope.Start)];
    }
}
