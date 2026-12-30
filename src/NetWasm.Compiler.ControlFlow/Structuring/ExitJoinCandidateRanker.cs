// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// The blocks outside the loop that every exit reaches without leaving the allowed blocks, the nearest to all the exits
// first (the least total distance, then the least greatest distance, then the lowest block), at most MaximumCandidates.
// The exits are followed one step at a time together, and no farther than the block asked for needs: of the blocks that
// all have reached after so many steps, one whose total distance is at most a step more comes before all still to come,
// whose greatest distance alone is that. Following every exit to the end first would cost each of a row of protected
// blocks a walk over the rest of the method.
internal sealed class ExitJoinCandidateRanker : IExitJoinCandidateRanker
{
    private const int MaximumCandidates = 64;

    public IEnumerable<int> Rank(ControlFlowGraph graph, IReadOnlyCollection<int> exits, ImmutableHashSet<int> loop,
        ImmutableHashSet<int> allowed) =>
        Nearest(graph, exits, loop, allowed).Take(MaximumCandidates);

    private static IEnumerable<int> Nearest(ControlFlowGraph graph, IReadOnlyCollection<int> exits, ImmutableHashSet<int> loop,
        ImmutableHashSet<int> allowed)
    {
        // Each exit's way: the blocks it has seen, and those it reached first with the last step.
        HashSet<int>[] seen = [.. exits.Select(exit => new HashSet<int> { exit })];
        List<int>[] ways = [.. exits.Select(exit => new List<int> { exit })];
        var reached = new Dictionary<int, (int Exits, int Total)>();
        var ranked = new PriorityQueue<int, (int Total, int Greatest, int Block)>();
        for (var steps = 0; ways.Any(way => way.Count > 0); steps++)
        {
            foreach (var block in ways.SelectMany(way => way))
            {
                var (before, total) = reached.GetValueOrDefault(block);
                reached[block] = (before + 1, total + steps);
                if (before + 1 == ways.Length) ranked.Enqueue(block, (total + steps, steps, block));
            }
            while (ranked.TryPeek(out var nearest, out var distance) && distance.Total <= steps + 1)
            {
                ranked.Dequeue();
                yield return nearest;
            }
            for (var exit = 0; exit < ways.Length; exit++)
            {
                ways[exit] = [.. ways[exit].SelectMany(block => graph.Successors[block])
                    .Where(block => allowed.Contains(block) && !loop.Contains(block) && seen[exit].Add(block))];
            }
        }
        while (ranked.TryDequeue(out var block, out _)) yield return block;
    }
}
