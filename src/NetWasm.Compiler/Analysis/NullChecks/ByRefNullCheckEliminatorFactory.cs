// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks;

internal sealed class ByRefNullCheckEliminatorFactory : IByRefNullCheckEliminatorFactory
{
    public IByRefNullCheckEliminator Create(IControlFlowGraphBuilder graphs, ITypedStackValidator stacks,
        IControlFlowDominanceAnalyzer dominance, ICalledMethodResolver calledMethods, IRuntimeIntrinsicRegistry intrinsics,
        WasmOptimizationSettings settings, int nativeIntegerSize)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return new ByRefNullCheckEliminator(graphs, stacks,
            ByRefNullCheckPlannerFactory.Create(dominance, new StackEffectResolver(calledMethods), calledMethods, intrinsics,
                IntegerRangeAnalysisFactory.Create(new StackEffectResolver(calledMethods), NoDeclaredValueRanges.Instance),
                ArrayIndexBoundsAnalysisFactory.Create(new StackEffectResolver(calledMethods)), nativeIntegerSize),
            settings.ByRefNullCheckElimination != ByRefNullCheckEliminationPolicy.Disabled);
    }
}
