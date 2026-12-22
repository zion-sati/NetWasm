// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Lowering;

internal sealed class RuntimeAsyncRouteFinder : IRuntimeAsyncRouteFinder
{
    // Each await's enclosing points, outermost first (longest, then earliest), from one sweep over the awaits in offset
    // order with the points open at each: points open at their start and close past their end, kept ordered as the chain
    // is. Then, per point, the awaits it holds and its place in each one's chain.
    public RuntimeAsyncRoutes Find(
        ImmutableArray<RuntimeAsyncSite> sites,
        ImmutableArray<RuntimeAsyncPoint> points,
        IReadOnlyDictionary<int, CilBodyLabel> labels)
    {
        var order = Comparer<int>.Create((left, right) =>
        {
            var bySize = (points[right].End - points[right].Start).CompareTo(points[left].End - points[left].Start);
            if (bySize != 0) return bySize;
            var earlier = points[left].Start.CompareTo(points[right].Start);
            return earlier != 0 ? earlier : left.CompareTo(right);
        });
        var open = new SortedSet<int>(order);
        var closing = new PriorityQueue<int, int>();
        var byStart = Enumerable.Range(0, points.Length).OrderBy(index => points[index].Start).ToArray();
        var chains = new IReadOnlyList<int>[sites.Length];
        var held = new List<(int Site, int Position)>[points.Length];
        for (var index = 0; index < points.Length; index++) held[index] = [];
        var next = 0;
        for (var site = 0; site < sites.Length; site++)
        {
            var offset = sites[site].Offset;
            while (next < byStart.Length && points[byStart[next]].Start <= offset)
            {
                open.Add(byStart[next]);
                closing.Enqueue(byStart[next], points[byStart[next]].End);
                next++;
            }
            while (closing.TryPeek(out var point, out var end) && end < offset)
            {
                closing.Dequeue();
                open.Remove(point);
            }
            var chain = new List<int>(open);
            chains[site] = chain;
            for (var position = 0; position < chain.Count; position++) held[chain[position]].Add((site, position));
        }
        var byPoint = new Dictionary<RuntimeAsyncPoint, IReadOnlyList<(int Site, int Position)>>(
            ReferenceEqualityComparer.Instance);
        for (var index = 0; index < points.Length; index++) byPoint[points[index]] = held[index];
        return new(sites, points, chains, byPoint, labels);
    }
}
