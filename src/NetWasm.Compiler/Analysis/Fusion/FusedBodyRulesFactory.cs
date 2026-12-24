// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.Analysis.BlockLayout;
using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Fusion;

// What a fused method still shows of the object it had, in the order one rule leaves work for the next. The foreach's
// finally is empty once nothing reads what Dispose stores, and only without its region do the state's paths join up. The
// blocks go in order once those paths are settled, and only then is a copy next to the code that reads it, and the null
// an iterator's field started with stored over before anything reads it.
internal static class FusedBodyRulesFactory
{
    public static IMethodRewriteRule[] Create(IControlFlowGraphBuilder graphs, IControlFlowDominanceAnalyzer dominance,
        ICalledMethodResolver calledMethods, IMethodRewriteRule unusedValues, IMethodRewriteRule emptyFinallies, int stateGrowth) =>
    [
        unusedValues,
        emptyFinallies,
        LocalStateThreaderFactory.Create(graphs, dominance, calledMethods, stateGrowth),
        new BlockLayoutRewriter(graphs, new BlockOrderPlanner(dominance, new LoopNestForestBuilder()), new OrderedBlockWriter(new BranchInverter())),
        new CopiedLocalRewriter(new CopiedLocalFinder(new NonFallthroughEntryFinder(), new LocalUseReader())),
        new UnreachedStoreRewriter(graphs, new ReachingStores(StoredSlots.Locals), new AddressTakenVariableFinder()),
        unusedValues,
    ];
}
