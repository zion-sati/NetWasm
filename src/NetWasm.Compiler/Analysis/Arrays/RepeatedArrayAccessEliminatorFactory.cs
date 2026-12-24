// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

internal sealed class RepeatedArrayAccessEliminatorFactory : IRepeatedArrayAccessEliminatorFactory
{
    public IRepeatedArrayAccessEliminator Create(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks,
        IControlFlowDominanceAnalyzer dominance, ICalledMethodResolver calledMethods, IFieldLoadEffectsFactory effects,
        IVersionMarkReader marks, WasmOptimizationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var ranks = new RectangularRankFinder();
        var recorders = new ArrayAccessRecorderRegistry(
        [
            new ElementAccessRecorder(),
            new RectangularAccessRecorder(ranks),
            new FieldReceiverRecorder(),
            new CallReceiverRecorder(calledMethods),
        ]);
        return new RepeatedArrayAccessEliminator(graphs, stacks,
            new RepeatedArrayAccessPlanner(new StableSlotFinder(), effects, new ArrayAccessOriginTracker(ranks, marks), recorders,
                new DominatedAccessProver(dominance), new AddressTakenVariableFinder()),
            settings.ArrayBoundsCheckElimination == ArrayBoundsCheckEliminationPolicy.Conservative);
    }
}
