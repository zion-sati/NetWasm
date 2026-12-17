// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays;

internal sealed class ArrayBoundsCheckEliminatorFactory : IArrayBoundsCheckEliminatorFactory
{
    public IArrayBoundsCheckEliminator Create(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, IControlFlowDominanceAnalyzer dominance,
        WasmOptimizationSettings settings, ArrayLoopNonZeroReadServices? nonZeroReads = null)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var induction = new ArrayLoopInductionAnalyzer(new ControlFlowNaturalLoopAnalyzer(dominance), dominance);
        // The copy's span reads skip their null checks where the settings version loops for them.
        var marks = settings.ByRefNullCheckElimination == ByRefNullCheckEliminationPolicy.VersionedLoops ? nonZeroReads : null;
        // Versioning copies a loop, so it runs only where loops are unrolled, trading size for speed.
        // A failed test calls the method's loop twin where the settings place versions so (LoopVersionPlacementPolicy).
        Loops.ILoopVersionFallback fallback = settings.LoopVersionPlacement == LoopVersionPlacementPolicy.MethodTwin && marks is not null
            ? new Loops.LoopTwinVersionFallback(new Loops.EffectFreeEntryPaths(graphs, marks.Intrinsics))
            : Loops.InFunctionLoopVersionFallback.Instance;
        var versioner = settings.LoopUnrolling == LoopUnrollingPolicy.Bounded
            ? new ArrayLoopVersioner(graphs, stacks,
                new ArrayLoopVersionPlanner(induction, marks is null ? null : new ArrayLoopNonZeroReadFinder(marks.CalledMethods, marks.Intrinsics)),
                fallback, ArrayLoopVersioner.LoopInstructionBudget, marks?.Methods)
            : null;
        return new ArrayBoundsCheckEliminator(graphs, stacks,
            new ArrayBoundsCheckEliminationPlanners([new ArrayBoundsCheckEliminationPlanner(induction, dominance), new FreshArrayIndexPlanner()]),
            settings.ArrayBoundsCheckElimination == ArrayBoundsCheckEliminationPolicy.Conservative,
            versioner);
    }
}
