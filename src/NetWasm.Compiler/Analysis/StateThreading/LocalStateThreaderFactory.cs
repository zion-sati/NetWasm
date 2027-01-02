// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal static class LocalStateThreaderFactory
{
    // The locals left out hold no state it threads: those handlers use, or none, and then their stores stay. One that is set by
    // a store that counts is a state too.
    public static LocalStateThreader Create(IControlFlowGraphBuilder graphs, IControlFlowDominanceAnalyzer dominance,
        ICalledMethodResolver calledMethods, int growth, IHandledLocalFinder leftOut, ICountingStoreFinder counting)
    {
        var copies = new CopySourceReader(new SlotAccessReader());
        return Create(graphs, dominance, calledMethods, growth, new StateLocalFinder(new SlotAccessReader(), leftOut, counting, copies), counting, int.MaxValue,
            static paths => paths);
    }

    // The most numbers one that counts takes: Concat's state goes from 1 to 4.
    private const int MaximumCount = 4;

    // For a state that counts through a few numbers: each is a state of its own, and so are those worked out from it. Only such a one
    // has several sources in turn; elsewhere a copied step would leave a loop with two ways back.
    public static LocalStateThreader CreateForCounts(IControlFlowGraphBuilder graphs, IControlFlowDominanceAnalyzer dominance,
        ICalledMethodResolver calledMethods, int growth, IHandledLocalFinder leftOut, ICountingStoreFinder counting) =>
        Create(graphs, dominance, calledMethods, growth, new CountedStateLocalFinder(new StateLocalFinder(new SlotAccessReader(), leftOut, counting,
            new MovedSourceReader(new CopySourceReader(new SlotAccessReader()))), counting), new NoCountingStores(), MaximumCount,
            static paths => new SingleEntryPathFinder(paths, new IrreducibleCycleSplitter()));

    // The stores of `unsettled` leave their local's number unknown.
    private static LocalStateThreader Create(IControlFlowGraphBuilder graphs, IControlFlowDominanceAnalyzer dominance, ICalledMethodResolver calledMethods,
        int growth, IStateLocalFinder states, ICountingStoreFinder unsettled, int maximumNumbers, Func<IStatePathFinder, IStatePathFinder> entered)
    {
        var slots = new SlotAccessReader();
        var handlers = new HandlerCodeReader();
        var numbers = new StateNumberWriter();
        var erased = new StateNumberEraser();
        var destinations = new StateDestinationResolver();
        var layouts = new StateLayoutPlanner(new CopyPlaceFinder());
        var operations = new StateOperationEvaluator(new IntegerComparisonOperationDecider());
        return new(states,
            new ThreadableCodeReader(new SwitchCaseReader(), unsettled), new StateThreadedMethodReader(new HandledLocalFinder(handlers)), graphs,
            entered(new StatePathFinder(new StateEntryFinder(), new StateLivenessReader(), new LostStateFinder(handlers), new SwitchCaseStateEvaluator(new StateBlockEvaluator(
            [
                new StoredStateRunner(slots, numbers),
                new StateAccessRunner(slots, numbers, erased),
                new KnownValueRunner(numbers, erased),
                new StateOperationRunner(operations, numbers, erased),
                new StateBranchRunner(operations, erased),
                new StateExitRunner(),
                new KeptInstructionRunner(new StackEffectResolver(calledMethods)),
            ], erased)), maximumNumbers)),
            new RegionPathVerifier(new RegionBoundBlockFinder(), destinations, layouts),
            new UntestedLoopVerifier(new ControlFlowNaturalLoopAnalyzer(dominance)),
            new StatePathWriter(destinations, layouts), new SingleEntryLoopProver(dominance), growth);
    }
}
