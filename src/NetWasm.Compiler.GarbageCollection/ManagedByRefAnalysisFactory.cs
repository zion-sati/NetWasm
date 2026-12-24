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
        IReplaceableMethodClassifier replaceable,
        IIndexedWorkExecutor work,
        int workerCount) =>
        new ManagedByRefEffectAnalyzer(Arguments(replaceable), Bodies(methods, intrinsics, replaceable), work, workerCount);

    public static IManagedByRefMethodSummarizer CreateSummarizer(IMethodRepository methods, IRuntimeIntrinsicRegistry intrinsics,
        IReplaceableMethodClassifier replaceable) =>
        new ManagedByRefMethodSummarizer(Arguments(replaceable), Bodies(methods, intrinsics, replaceable));

    private static ReplaceableMethodArgumentFinder Arguments(IReplaceableMethodClassifier replaceable) =>
        new(replaceable, new ByRefArgumentFinder(new ArgumentTypeReader()));

    private static ReplaceableMethodBodyAnalyzer Bodies(IMethodRepository methods, IRuntimeIntrinsicRegistry intrinsics,
        IReplaceableMethodClassifier replaceable) =>
        new(replaceable, ByRefBodyAnalyzerFactory.Create(methods, intrinsics));
}
