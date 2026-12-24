// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.Continuations;

namespace NetWasm.Compiler.GarbageCollection;

// The analyzer composed of its actors.
public sealed class StackStorageContinuationAnalyzerFactory : IStackStorageContinuationAnalyzerFactory
{
    public IStackStorageContinuationAnalyzer Create()
    {
        var router = new CleanupRouter();
        return new StackStorageContinuationAnalyzer(
            new TryChainFinder(),
            new CleanupEndFinder(),
            new FilterBlockFinder(),
            new LeaveEdgeWriter(router),
            new ThrowEdgeWriter(router),
            new ExceptionalTransferClassifier());
    }
}
