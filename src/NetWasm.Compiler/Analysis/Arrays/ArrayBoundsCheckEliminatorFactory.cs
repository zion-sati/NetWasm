// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal sealed class ArrayBoundsCheckEliminatorFactory : IArrayBoundsCheckEliminatorFactory
{
    // The proofs of element accesses within their arrays: a counted loop's, an array initializer's, the accesses a
    // versioned loop's copy marks (InBoundsIndex), and those at a remainder of the length, wherever the proof is planned again.
    internal static IArrayBoundsCheckEliminationPlanner Planner(
        IControlFlowDominanceAnalyzer dominance, IRuntimeIntrinsicRegistry intrinsics) =>
        Planner(new ArrayLoopInductionAnalyzerFactory().Create(dominance), dominance, intrinsics);

    private static ArrayBoundsCheckEliminationPlanners Planner(
        IArrayLoopInductionAnalyzer induction, IControlFlowDominanceAnalyzer dominance, IRuntimeIntrinsicRegistry intrinsics)
    {
        var slots = new HeldSlotsReader(new StackValueOriginAnalysis(), new StoredSlotReader(new SlotAccessReader()), new AddressTakenVariableFinder());
        var held = new HeldSlotResolver();
        return new([
            new ArrayBoundsCheckEliminationPlanner(induction, dominance,
                new LoopBoundArrayFinder(slots, new ArrayLengthLocalFinder(held)),
                new ValueOriginTracker()),
            new FreshArrayIndexPlanner(new AddressTakenLocalFinder(), new FreshArrayStackReconciler(), new FreshArrayAccessChecker(),
                new FreshArrayInstructionTracker()),
            new InBoundsIndexAccessPlanner(new StackValueOriginAnalysis(), intrinsics, new AddressTakenVariableFinder()),
            new RemainderIndexPlanner(slots, held),
        ]);
    }

    public IArrayBoundsCheckEliminator Create(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, IControlFlowDominanceAnalyzer dominance,
        IRuntimeIntrinsicRegistry intrinsics, WasmOptimizationSettings settings, ArrayLoopNonZeroReadServices nonZeroReads)
    {
        ArgumentNullException.ThrowIfNull(intrinsics);
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(nonZeroReads);
        var induction = new ArrayLoopInductionAnalyzerFactory().Create(dominance);
        // The copy's span reads skip their null checks where the settings version loops for them.
        var marks = settings.ByRefNullCheckElimination == ByRefNullCheckEliminationPolicy.VersionedLoops ? nonZeroReads : null;
        // Versioning copies a loop, so it runs only where loops are unrolled, trading size for speed.
        // A failed test calls the method's loop twin where the settings place versions so (LoopVersionPlacementPolicy).
        Loops.ILoopVersionFallback fallback = settings.LoopVersionPlacement == LoopVersionPlacementPolicy.MethodTwin && marks is not null
            ? new Loops.LoopTwinVersionFallback(new Loops.EffectFreeEntryPaths(graphs, marks.Intrinsics), new Loops.HeldValueCounter(graphs, stacks))
            : Loops.InFunctionLoopVersionFallback.Instance;
        var versioner = settings.LoopUnrolling == LoopUnrollingPolicy.Bounded
            ? new ArrayLoopVersioner(graphs, stacks,
                ArrayLoopVersionPlannerFactory.Create(induction, marks is null ? null : new ArrayLoopNonZeroReadFinder(marks.CalledMethods, marks.Intrinsics)),
                fallback, ArrayLoopVersioner.LoopInstructionBudget, marks?.Methods)
            : null;
        return new ArrayBoundsCheckEliminator(graphs, stacks,
            Planner(induction, dominance, intrinsics),
            GuardedIndexes.GuardedElementAccessFinderFactory.Create(nonZeroReads.CalledMethods, dominance),
            settings.ArrayBoundsCheckElimination == ArrayBoundsCheckEliminationPolicy.Conservative,
            versioner);
    }
}
