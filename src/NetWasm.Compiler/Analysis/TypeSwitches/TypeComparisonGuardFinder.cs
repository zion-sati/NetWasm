// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.TypeSwitches;

// The block a comparison's equal edge leads to, when the comparison guards it. Without such a block
// (`t == typeof(A) || t == typeof(B)`, whose equal edges join) the comparison guards only its own typeof.
internal sealed class TypeComparisonGuardFinder : ITypeComparisonGuardFinder
{
    public int? Find(ControlFlowGraph graph, DominatorTree tree, TypeComparisonSite site, IReadOnlyList<int> blockOf)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(site);
        ArgumentNullException.ThrowIfNull(blockOf);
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
}
