// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.BlockLayout;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.LocalValues;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.Analysis.RepeatedTests;
using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.Analysis.StateThreading.Counters;
using NetWasm.Compiler.Analysis.StateThreading.Entries;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion;

// What a fused method still shows of the object it had, in the order one rule leaves work for the next. The foreach's
// finally is empty once nothing reads what Dispose stores, and only without its region do the state's paths join up. The
// blocks go in order once those paths are settled, and only then is a copy next to the code that reads it, and the null
// an iterator's field started with stored over before anything reads it.
//
// A state that goes on counting, as Take's does, never comes back to where it started: its ranges say so once its first
// steps are paths of their own.
//
// Protected blocks are taken apart at their entry first, for an iterator that loops over another sequence. That copies
// their handlers, so the rules without it are there for a method that has no room for the copies.
internal static class FusedBodyRulesFactory
{
    public static IMethodRewriteRule[][] Create(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, IControlFlowDominanceAnalyzer dominance,
        ICalledMethodResolver calledMethods, IMethodRewriteRule unusedValues, IMethodRewriteRule emptyFinallies,
        INonThrowingInstructionClassifier quiet, int stateGrowth)
    {
        var none = new MethodSpecializer([]);
        var settled = new RangeBranchRewriter(graphs, stacks,
            IntegerRangeAnalysisFactory.Create(new StackEffectResolver(calledMethods), NoDeclaredValueRanges.Instance, new SlotSumReader()),
            new BranchDecider(new BranchNarrower()), orderings: none, threading: none, ConstantBranchFoldingFactory.Create(graphs), enabled: true);
        IMethodRewriteRule[] unreadCode =
        [
            new UnreachedStoreRewriter(graphs, new ReachingStores(StoredSlots.Locals), new AddressTakenVariableFinder()),
            unusedValues,
        ];
        var counters = new CounterRebaser(new LocalMethodReader(new AddressTakenVariableFinder()), new NonFallthroughEntryFinder(), new LocalUseReader(),
            new CounterReader(), graphs, new ReachingStores(StoredSlots.LocalsAndTheirStart));
        var states = new CountedStateDetector(new CountingStoreFinder());
        var followed = LocalStateThreaderFactory.CreateForCounts(graphs, dominance, calledMethods, stateGrowth, new HandledLocalFinder(new HandlerCodeReader()),
            new StateCountingStoreFinder(new CountingStoreFinder()));
        IMethodRewriteRule[] Rules(params IMethodRewriteRule[] threading) =>
        [
            unusedValues,
            emptyFinallies,
            new BranchValueThreader(graphs, stacks, dominance, new PureInstructionEffectReader(new ArgumentKindReader()), new BranchEntryCounter()),
            // What the ranges settle first is a test less in each state's copy.
            new CountedStateRules(states, [settled]),
            new StoredNullThreader(new BranchEntryCounter(), new SharedRegionDecider()),
            followed,
            .. threading,
            // The switch reads a copy of the state, and the count is another local.
            new CountedStateRules(states, [.. LocalValueRulesFactory.Create(graphs, unreadCode), counters]),
            settled,
            new LoopEntryCopier(graphs, new LoopEntryFinder(dominance, new LoopNestForestBuilder())),
            BlockLayoutRewriterFactory.Create(graphs, dominance),
            new CopiedLocalRewriter(new CopiedLocalFinder(new NonFallthroughEntryFinder(), new LocalUseReader())),
            // Off the paths that tested it, a state is stored over before anything reads it, and the store after it then only
            // repeats the one before.
            .. unreadCode,
            .. LocalValueRulesFactory.Create(graphs, unreadCode),
            .. unreadCode,
        ];
        return
        [
            Rules(
                RegionEntryThreaderFactory.Create(graphs, stacks, dominance, calledMethods, quiet, stateGrowth),
                new IdleBranchRemover(),
                unusedValues,
                new QuietHandlerRemover(new QuietHandlerFinder(quiet)),
                emptyFinallies),
            Rules(LocalStateThreaderFactory.Create(graphs, dominance, calledMethods, stateGrowth, new HandledLocalFinder(new HandlerCodeReader()),
                new StateCountingStoreFinder(new CountingStoreFinder()))),
        ];
    }
}
