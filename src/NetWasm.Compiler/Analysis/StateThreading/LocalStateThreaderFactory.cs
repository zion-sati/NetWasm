// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal static class LocalStateThreaderFactory
{
    // The locals left out hold no state it threads: those handlers use, or none, and then their stores stay.
    public static LocalStateThreader Create(IControlFlowGraphBuilder graphs, IControlFlowDominanceAnalyzer dominance,
        ICalledMethodResolver calledMethods, int growth, IHandledLocalFinder leftOut)
    {
        var slots = new SlotAccessReader();
        var handlers = new HandlerCodeReader();
        var numbers = new StateNumberWriter();
        var erased = new StateNumberEraser();
        var destinations = new StateDestinationResolver();
        var layouts = new StateLayoutPlanner(new CopyPlaceFinder());
        var operations = new StateOperationEvaluator(new IntegerComparisonOperationDecider());
        return new(new StateLocalFinder(slots, leftOut),
            new StateThreadedMethodReader(new SwitchCaseReader(), new HandledLocalFinder(handlers)), graphs,
            new StatePathFinder(new StateEntryFinder(), new StateLivenessReader(), new LostStateFinder(handlers), new SwitchCaseStateEvaluator(new StateBlockEvaluator(
            [
                new HandledStateRunner(slots, numbers),
                new StateAccessRunner(slots, numbers, erased),
                new KnownValueRunner(numbers, erased),
                new StateOperationRunner(operations, numbers, erased),
                new StateBranchRunner(operations, erased),
                new StateExitRunner(),
                new KeptInstructionRunner(new StackEffectResolver(calledMethods)),
            ], erased))),
            new RegionPathVerifier(new RegionBoundBlockFinder(), destinations, layouts),
            new UntestedLoopVerifier(new ControlFlowNaturalLoopAnalyzer(dominance)),
            new StatePathWriter(destinations, layouts), new SingleEntryLoopProver(dominance), growth);
    }
}
