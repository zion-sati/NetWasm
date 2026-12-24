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
// predecessor and immediate dominator (TypeComparisonGuardFinder): the block runs only when the types are equal, and so
// does every block it dominates (TypeSwitchRegionAssigner), over the graph's normal and exceptional edges
// (ExceptionalDominanceAnalyzer). This joins them: each comparison's group, and each instruction's. The dominator tree is
// built only for a body with a comparison.
internal sealed class TypeSwitchPartitioner(ITypeComparisonSiteFinder sites, IExceptionalDominanceAnalyzer dominance,
    ITypeComparisonGuardFinder guards, ITypeSwitchRegionAssigner regions) : ITypeSwitchPartitioner
{
    private readonly ITypeComparisonSiteFinder _sites = sites ?? throw new ArgumentNullException(nameof(sites));
    private readonly IExceptionalDominanceAnalyzer _dominance = dominance ?? throw new ArgumentNullException(nameof(dominance));
    private readonly ITypeComparisonGuardFinder _guards = guards ?? throw new ArgumentNullException(nameof(guards));
    private readonly ITypeSwitchRegionAssigner _regions = regions ?? throw new ArgumentNullException(nameof(regions));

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
        var tree = _dominance.Analyze(graph);
        // The block each comparison with a region guards, by that block.
        var guarded = new Dictionary<int, int>();
        for (var site = 0; site < found.Length; site++)
        {
            if (_guards.Find(graph, tree, found[site], blockOf) is { } block) guarded.Add(block, site);
        }
        var blockGroup = _regions.Assign(graph, tree, guarded);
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
}
