// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;

namespace NetWasm.Compiler.Analysis;

internal sealed class ManagedByRefEffectAnalyzerFactory(
    IIndexedWorkExecutor work,
    CompilerParallelism parallelism) :
    IManagedByRefEffectAnalyzerFactory
{
    private readonly IIndexedWorkExecutor _work = work ??
        throw new ArgumentNullException(nameof(work));
    private readonly CompilerParallelism _parallelism = parallelism ??
        throw new ArgumentNullException(nameof(parallelism));

    public IManagedByRefEffectAnalyzer Create(
        IMethodRepository methods,
        IRuntimeIntrinsicRegistry intrinsics,
        IReplaceableMethodClassifier replaceable) =>
        ManagedByRefAnalysisFactory.CreateAnalyzer(methods, intrinsics, replaceable, _work, _parallelism.WorkerCount);
}
