// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// A comparison guards the block its equal edge leads to when that block has the comparison's block as its only
// predecessor and immediate dominator: the block runs only when the types are equal, and so does every block it
// dominates. A handler runs only when its protected code throws, so the dominators are those of the graph with its
// exceptional edges: a handler is dominated by what dominates its try, and is in a region only when its protected code
// is, as is the code after a try and its handlers. Without such a block (`t == typeof(A) || t == typeof(B)`) the
// comparison guards only its own typeof. One walk of the dominator tree gives each block its innermost region; the
// dominator tree is built only for a body with a comparison. The work is linear in the body after the dominator tree.
internal sealed class TypeSwitchPartitioner(ITypeComparisonSiteFinder sites, IDominatorTreeBuilder dominators)
    : ITypeSwitchPartitioner
{
    private readonly ITypeComparisonSiteFinder _sites = sites ?? throw new ArgumentNullException(nameof(sites));
    private readonly IDominatorTreeBuilder _dominators = dominators ?? throw new ArgumentNullException(nameof(dominators));

    public TypeSwitchPartition? Partition(ControlFlowGraph graph)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var body = graph.MethodBody;
        var found = _sites.Find(body);
        if (found.IsEmpty) return null;
        var instructions = body.Instructions;
        var blockOf = new int[instructions.Length];
        var indexOf = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++) indexOf.Add(instructions[index].Offset, index);
        foreach (var block in graph.Blocks)
        {
            foreach (var instruction in block.Instructions) blockOf[indexOf[instruction.Offset]] = block.Index;
        }
        var tree = Dominators(graph);
        // The block each comparison with a region guards, by that block.
        var guarded = new Dictionary<int, int>();
        for (var site = 0; site < found.Length; site++)
        {
            if (Guarded(graph, tree, found[site], blockOf) is { } block) guarded.Add(block, site);
        }
        var blockGroup = Regions(graph, tree, guarded);
        var groups = ImmutableArray.CreateBuilder<TypeSwitchPartition.Group>(found.Length);
        var partition = new int[instructions.Length];
        for (var index = 0; index < instructions.Length; index++) partition[index] = blockGroup[blockOf[index]];
        for (var site = 0; site < found.Length; site++)
        {
            // A comparison lies in the group of its own block; its typeof is its own group's.
            groups.Add(new(found[site], blockGroup[blockOf[found[site].Token]] - 1));
            partition[found[site].Token] = site + 1;
            partition[found[site].Materialize] = site + 1;
        }
        return new(groups.MoveToImmutable(), [.. partition]);
    }

    // The dominator tree of the reachable blocks over their normal and exceptional edges, rooted at the entry (and at any
    // block nothing else reaches).
    private DominatorTree Dominators(ControlFlowGraph graph)
    {
        var blocks = graph.ReachableBlocks;
        var inbound = new Dictionary<int, ImmutableArray<int>>(graph.Blocks.Length);
        var outbound = new Dictionary<int, ImmutableArray<int>>(graph.Blocks.Length);
        var roots = new List<int>();
        foreach (var block in blocks)
        {
            inbound.Add(block, [.. graph.Predecessors[block].Concat(graph.ExceptionalPredecessors[block]).Where(blocks.Contains)]);
            outbound.Add(block, [.. graph.Successors[block].Concat(graph.ExceptionalSuccessors[block]).Where(blocks.Contains)]);
            if (block == graph.Entry.Index || inbound[block].IsEmpty) roots.Add(block);
        }
        return _dominators.Build(new DominanceProblem(blocks, roots,
            BlockEdgeDictionary.From(inbound, graph.Blocks.Length), BlockEdgeDictionary.From(outbound, graph.Blocks.Length)));
    }

    // The block a comparison's equal edge leads to, when the comparison guards it.
    private static int? Guarded(ControlFlowGraph graph, DominatorTree tree, TypeComparisonSite site, int[] blockOf)
    {
        if (site.Branch < 0) return null;
        // The branch ends its block, as every instruction with a branch target does.
        var test = blockOf[site.Branch];
        if (!graph.ReachableBlocks.Contains(test)) return null;
        var (taken, notTaken) = graph.GetConditionalTargets(test);
        var equal = site.TakenWhenEqual ? taken : notTaken;
        return taken != notTaken && graph.Predecessors[equal] is [var only] && only == test &&
            tree.ImmediateDominator(equal) == test
            ? equal
            : null;
    }

    // Each block's innermost region, numbered from 1 (0 for none): one walk of the dominator tree from each root.
    private static int[] Regions(ControlFlowGraph graph, DominatorTree tree, Dictionary<int, int> guarded)
    {
        var regions = new int[graph.Blocks.Length];
        var children = new List<int>?[graph.Blocks.Length];
        var stack = new Stack<(int Block, int Region)>();
        foreach (var block in graph.ReachableBlocks.Order())
        {
            if (tree.ImmediateDominator(block) is int parent) (children[parent] ??= []).Add(block);
            else stack.Push((block, 0));
        }
        while (stack.TryPop(out var item))
        {
            var region = guarded.TryGetValue(item.Block, out var site) ? site + 1 : item.Region;
            regions[item.Block] = region;
            if (children[item.Block] is { } below)
            {
                foreach (var child in below) stack.Push((child, region));
            }
        }
        return regions;
    }
}
