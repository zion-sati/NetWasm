// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection;

// Composes the by-ref effect analyses: the whole program's and one method's.
public static class ManagedByRefAnalysisFactory
{
    public static IManagedByRefEffectAnalyzer CreateAnalyzer(
        IMethodRepository methods,
        IRuntimeIntrinsicRegistry intrinsics,
        IIndexedWorkExecutor work,
        int workerCount) =>
        new ManagedByRefEffectAnalyzer(
            new ByRefArgumentFinder(new ArgumentTypeReader()),
            ByRefBodyAnalyzerFactory.Create(methods, intrinsics),
            work,
            workerCount);

    public static IManagedByRefMethodSummarizer CreateSummarizer(IMethodRepository methods, IRuntimeIntrinsicRegistry intrinsics) =>
        new ManagedByRefMethodSummarizer(
            new ByRefArgumentFinder(new ArgumentTypeReader()),
            ByRefBodyAnalyzerFactory.Create(methods, intrinsics));
}
