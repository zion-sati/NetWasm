// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.GarbageCollection.ByRefEffects;

// Composes the analysis of one body.
internal static class ByRefBodyAnalyzerFactory
{
    internal static IByRefBodyAnalyzer Create(IMethodRepository methods, IRuntimeIntrinsicRegistry intrinsics) =>
        new ByRefBodyAnalyzer(
            new ByRefInstructionApplier(
                new ArgumentTypeReader(),
                new ManagedCallEffectApplier(new ManagedCallReader(methods), new ManagedCallTargetFinder(), intrinsics)),
            new ProducedValueCounter(methods));
}
