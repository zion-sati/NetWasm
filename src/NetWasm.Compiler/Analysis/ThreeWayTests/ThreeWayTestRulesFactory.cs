// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ThreeWayTests;

// The tests of a comparison by several keys come apart first, one for each key's result, so that the folder then finds each
// right where the result is made or read.
internal static class ThreeWayTestRulesFactory
{
    public static IMethodRewriteRule Create(
        IControlFlowGraphBuilder graphs,
        ITypedStackValidator stacks,
        IControlFlowDominanceAnalyzer dominance,
        IReadOnlyList<IThreeWayComparisonReader> comparisons,
        IComparisonOperationDecider<long> decider)
    {
        var results = new ComparisonResultLocalFinder();
        return new MethodRewriteSequence(
        [
            new TieBreakTestSplitter(graphs, stacks, new PureInstructionEffectReader(new ArgumentKindReader()), new BranchEntryCounter(), results,
                new MethodRewriteSequence([ConstantBranchFoldingFactory.Create(graphs), new NopDropper()])),
            new JoinedComparisonTestCopier(graphs, new BlockWalker(), results),
            new ThreeWayCompareTestFolder(graphs, stacks, dominance, comparisons, new ThreeWayTestReader(), new ThreeWayTestDecider(decider)),
        ]);
    }
}
