// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// The blocks outside the loop that every exit reaches without leaving the allowed blocks, the nearest to all the exits
// first (the least total distance, then the least greatest distance, then the lowest block), at most MaximumCandidates.
internal sealed class ExitJoinCandidateRanker : IExitJoinCandidateRanker
{
    private const int MaximumCandidates = 64;

    public IReadOnlyList<int> Rank(ControlFlowGraph graph, IReadOnlyCollection<int> exits, ImmutableHashSet<int> loop,
        ImmutableHashSet<int> allowed)
    {
        var distances = exits.Select(exit => Distances(graph, exit, loop, allowed)).ToArray();
        return distances[0].Keys
            .Where(block => distances.All(distance => distance.ContainsKey(block)))
            .OrderBy(block => distances.Sum(distance => distance[block]))
            .ThenBy(block => distances.Max(distance => distance[block]))
            .ThenBy(block => block)
            .Take(MaximumCandidates)
            .ToArray();
    }

    private static Dictionary<int, int> Distances(ControlFlowGraph graph, int start, ImmutableHashSet<int> loop,
        ImmutableHashSet<int> allowed)
    {
        var distances = new Dictionary<int, int> { [start] = 0 };
        var pending = new Queue<int>([start]);
        while (pending.TryDequeue(out var block))
        {
            foreach (var successor in graph.Successors[block])
            {
                if (!allowed.Contains(successor) || loop.Contains(successor) || distances.ContainsKey(successor))
                    continue;
                distances[successor] = distances[block] + 1;
                pending.Enqueue(successor);
            }
        }
        return distances;
    }
}
