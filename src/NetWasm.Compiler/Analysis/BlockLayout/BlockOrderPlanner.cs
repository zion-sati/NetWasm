// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.BlockLayout;

// The order a C# compiler writes a method in, which the loop passes read. Code comes before what it goes on to, the blocks
// of a loop stay together, and a loop that tests at its top whether to go on has the test after its body: it is entered by
// a jump to the test, whose branch back is then the loop's only one.
internal sealed class BlockOrderPlanner(IControlFlowDominanceAnalyzer dominance, ILoopNestForestBuilder loops) : IBlockOrderPlanner
{
    private readonly IControlFlowDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly ILoopNestForestBuilder _loops = loops ?? throw new ArgumentNullException(nameof(loops));

    public ImmutableArray<int>? Plan(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        if (_loops.Build(graph, _dominance.Analyze(graph, graph.Entry.Index, graph.ReachableBlocks)) is not { } forest) return null;
        var parents = forest.Nests.SelectMany(static nest => nest.Children.Select(child => (child.Header, Parent: nest.Header)))
            .ToDictionary(static pair => pair.Header, static pair => pair.Parent);
        // What each loop holds, by its header, and what no loop does. A loop stands in the one around it where its header
        // would: all that leads into it comes before its header, and all it leads to comes after.
        var members = forest.Nests.ToDictionary(static nest => nest.Header, static _ => new List<int>());
        var outside = new List<int>();
        List<int> Around(int header) => parents.TryGetValue(header, out var parent) ? members[parent] : outside;
        foreach (var block in CodeOrder(graph))
        {
            if (members.ContainsKey(block)) Around(block).Add(block);
            (forest.Innermost.TryGetValue(block, out var nest) ? members[nest.Header] : outside).Add(block);
        }
        foreach (var (header, blocks) in members)
        {
            if (!TestsAtTop(graph, header, blocks, members)) continue;
            blocks.RemoveAt(0);
            blocks.Add(header);
        }
        return Flattened(outside, members);
    }

    // The blocks so that each comes before those it goes on to, but for a loop's branches back, and the code after a branch
    // before the code it goes to where neither leads to the other.
    private static Stack<int> CodeOrder(ControlFlowGraph graph)
    {
        // Entering a protected block leads to its handlers, whatever in it can throw.
        var handlers = graph.MethodBody.ExceptionRegions
            .SelectMany(static region => new[] { (region.TryOffset, Handler: region.HandlerOffset), (region.TryOffset, Handler: region.FilterOffset ?? region.HandlerOffset) })
            .ToLookup(static pair => pair.TryOffset, pair => graph.GetBlockAtOffset(pair.Handler).Index);
        var finished = new Stack<int>();
        var seen = new HashSet<int> { graph.Entry.Index };
        var pending = new Stack<(int Block, IEnumerator<int> Successors)>();
        pending.Push((graph.Entry.Index, FarthestFirst(graph, handlers, graph.Entry.Index)));
        while (pending.TryPeek(out var visit))
        {
            if (!visit.Successors.MoveNext())
            {
                finished.Push(pending.Pop().Block);
            }
            else if (seen.Add(visit.Successors.Current))
            {
                pending.Push((visit.Successors.Current, FarthestFirst(graph, handlers, visit.Successors.Current)));
            }
        }
        return finished;
    }

    // The search finishes the block it enters last first, so the code right after a block goes last, and a handler, with what
    // only it leads to, first.
    private static IEnumerator<int> FarthestFirst(ControlFlowGraph graph, ILookup<int, int> handlers, int block)
    {
        var next = graph.Blocks[block].Terminator.NextOffset;
        return handlers[graph.Blocks[block].StartOffset]
            .Concat(graph.Successors[block].OrderBy(successor => graph.Blocks[successor].StartOffset == next)).GetEnumerator();
    }

    // Whether the header chooses between the loop's body and leaving, and no block that goes back to it can leave too: a loop
    // that tests at its end has its exit there already. A method starts at its first instruction, so the entry stays first.
    private static bool TestsAtTop(
        ControlFlowGraph graph, int header, List<int> blocks, Dictionary<int, List<int>> loops)
    {
        var inside = blocks.ToHashSet();
        var next = graph.Successors[header];
        return header != graph.Entry.Index && blocks.Count > 1 && next.Length == 2 && next.Count(inside.Contains) == 1 && !next.Contains(header) &&
            graph.Predecessors[header].Where(block => inside.Contains(block) && !loops.ContainsKey(block))
                .All(block => graph.Successors[block].All(inside.Contains));
    }

    private static ImmutableArray<int> Flattened(List<int> outside, Dictionary<int, List<int>> members)
    {
        var order = ImmutableArray.CreateBuilder<int>();
        var pending = new Stack<(List<int> Blocks, int Next, int? Header)>([(outside, 0, null)]);
        while (pending.TryPop(out var place))
        {
            if (place.Next == place.Blocks.Count) continue;
            var block = place.Blocks[place.Next];
            pending.Push(place with { Next = place.Next + 1 });
            // In its own loop a header is a block, and in the one around it the whole loop.
            if (block != place.Header && members.TryGetValue(block, out var loop))
            {
                pending.Push((loop, 0, block));
            }
            else
            {
                order.Add(block);
            }
        }
        return order.ToImmutable();
    }
}
