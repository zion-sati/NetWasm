// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection;

namespace NetWasm.Compiler.Pipeline;

internal sealed class ManagedByRefMethodSummarizerFactory : IManagedByRefMethodSummarizerFactory
{
    public IManagedByRefMethodSummarizer Create(IMethodRepository methods, IRuntimeIntrinsicRegistry intrinsics,
        IReplaceableMethodClassifier replaceable) =>
        ManagedByRefAnalysisFactory.CreateSummarizer(methods, intrinsics, replaceable);
}
