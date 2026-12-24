// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.StateThreading;

internal static class LocalStateThreaderFactory
{
    public static LocalStateThreader Create(IControlFlowGraphBuilder graphs, IControlFlowDominanceAnalyzer dominance,
        ICalledMethodResolver calledMethods, int growth)
    {
        var slots = new SlotAccessReader();
        var numbers = new StateNumberWriter();
        var erased = new StateNumberEraser();
        var operations = new StateOperationEvaluator(new IntegerComparisonOperationDecider());
        return new(new StateLocalFinder(slots), new SwitchCaseReader(), graphs,
            new StatePathFinder(new StateEntryFinder(), new StateLivenessReader(), new SwitchCaseStateEvaluator(new StateBlockEvaluator(
            [
                new StateAccessRunner(slots, numbers, erased),
                new KnownValueRunner(numbers, erased),
                new StateOperationRunner(operations, numbers, erased),
                new StateBranchRunner(operations, erased),
                new StateExitRunner(),
                new KeptInstructionRunner(new StackEffectResolver(calledMethods)),
            ], erased))),
            new RegionPathVerifier(new RegionBoundBlockFinder()),
            new UntestedLoopVerifier(new ControlFlowNaturalLoopAnalyzer(dominance)),
            new StatePathWriter(new StateDestinationResolver(), new StateLayoutPlanner()), new SingleEntryLoopProver(dominance), growth);
    }
}
