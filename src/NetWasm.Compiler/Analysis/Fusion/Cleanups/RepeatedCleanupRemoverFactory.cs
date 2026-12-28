// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.StateThreading;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Fusion.Cleanups;

internal static class RepeatedCleanupRemoverFactory
{
    public static RepeatedCleanupRemover Create(
        IControlFlowGraphBuilder graphs, IExactArgumentBodyReader bodies, IObjectArgumentUseReader uses, IAccessedFieldReader fields,
        IUnsharedObjectVerifier unshared) =>
        new(
            new CleanedObjectReader(unshared, new RegionLocalVerifier(graphs)),
            new RepeatableCleanupDecider(bodies, fields,
                new CleanupExitReader(bodies, uses, fields, graphs, new NonThrowingInstructionClassifier()),
                new IdleCleanupDecider(bodies, fields, new StateOperationEvaluator(new IntegerComparisonOperationDecider()))),
            new ExceptionRegionRemover());
}
