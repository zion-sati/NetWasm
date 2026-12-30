// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Metadata;

namespace NetWasm.Compiler.Analysis.Loops;

// Makes the counted loop of a foreach over an inlined enumerator the one a for loop compiles to. Once the loop counts as one, its
// Current's test repeats the loop's and goes, and the loop's own test reads its values with a sign. A count the loop's code keeps
// besides, as a query's index is, is then the counter's.
internal static class EnumeratorLoopRulesFactory
{
    public static IMethodRewriteRule Create(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, ICalledMethodResolver calledMethods,
        IMethodRewriteRule settledBranches, IReadOnlyList<IMethodRewriteRule> unreadCode, bool enabled)
    {
        if (!enabled) return new MethodRewriteSequence([]);
        var tests = new UnsignedLoopTestFinder();
        var ranges = IntegerRangeAnalysisFactory.CreateForUnsignedTests(new StackEffectResolver(calledMethods), ArrayLengthRanges.Instance);
        return new MethodRewriteSequence(
        [
            new FollowedRewriteRule(
                new NextIndexLoopNormalizer(new NonFallthroughEntryFinder(), new BranchLandingReader(), new RangeEntryChecker()),
                new UnsignedLoopRule(tests, new MethodRewriteSequence([settledBranches, new LoopTestSigner(tests, graphs, stacks, ranges)]))),
            new FollowedRewriteRule(
                LocalValueRulesFactory.CreateForCheckedCounters(graphs, unreadCode),
                new MethodRewriteSequence([new CheckedSumRewriter(graphs, stacks, ranges), .. unreadCode])),
        ]);
    }
}
