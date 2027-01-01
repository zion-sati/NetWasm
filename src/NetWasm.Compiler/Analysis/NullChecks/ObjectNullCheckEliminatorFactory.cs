// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks;

internal sealed class ObjectNullCheckEliminatorFactory : IObjectNullCheckEliminatorFactory
{
    public IObjectNullCheckEliminator Create(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks, IControlFlowDominanceAnalyzer dominance,
        ICalledMethodResolver calledMethods, IRuntimeIntrinsicRegistry intrinsics, WasmOptimizationSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new ObjectNullCheckEliminator(graphs, stacks, Planner(dominance, calledMethods, intrinsics),
            settings.NewObjectNullCheckElimination != NewObjectNullCheckEliminationPolicy.Disabled);
    }

    // What the eliminator proves of a body: objects newobj produced, and slots a test or an earlier access checked.
    public static IObjectNullCheckPlanner Planner(
        IControlFlowDominanceAnalyzer dominance, ICalledMethodResolver calledMethods, IRuntimeIntrinsicRegistry intrinsics)
    {
        var stackEffects = new StackEffectResolver(calledMethods);
        return new ObjectNullCheckPlanners([
            new UnprovenThisReceiverPlanner(ConstructedReceiverPlannerFactory.Create(dominance, stackEffects, calledMethods)),
            new CheckedSlotNullCheckPlanner(dominance, stackEffects, calledMethods, new ObjectReferenceAccesses(calledMethods, intrinsics),
                new AddressTakenVariableFinder(), new SlotCopyRecorder(), new FinallyStoredVariableFinder(new SlotAccessReader())),
        ]);
    }
}
