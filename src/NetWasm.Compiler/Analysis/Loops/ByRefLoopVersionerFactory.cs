// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.ByRefVersioning;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops;

internal static class ByRefLoopVersionerFactory
{
    public static IByRefLoopVersioner Create(
        IRuntimeIntrinsicRegistry intrinsics,
        IVectorLoopMethodResolver methods,
        IByRefLoopConditionReader conditions,
        ILoopVersionFallback fallback,
        bool enabled) =>
        Create(intrinsics, methods, Candidates(intrinsics, conditions, fallback), fallback, enabled);

    // Versions only the loops that hold loops.
    public static IByRefLoopVersioner CreateForNests(
        IRuntimeIntrinsicRegistry intrinsics,
        IVectorLoopMethodResolver methods,
        IByRefLoopConditionReader conditions,
        ILoopVersionFallback fallback,
        bool enabled) =>
        Create(intrinsics, methods, new NestCandidateFinder(Candidates(intrinsics, conditions, fallback)), fallback, enabled);

    private static ByRefCandidateFinder Candidates(
        IRuntimeIntrinsicRegistry intrinsics, IByRefLoopConditionReader conditions, ILoopVersionFallback fallback) =>
        new(conditions, fallback, new ByRefReadFinder(intrinsics, new StoreBypassDecider()), new CarriedReadCollector(new CounterInitialValueReader()), new ByRefLoopEntryFinder(), new AddressTakenVariableFinder());

    private static ByRefLoopVersioner Create(
        IRuntimeIntrinsicRegistry intrinsics,
        IVectorLoopMethodResolver methods,
        IByRefCandidateFinder candidates,
        ILoopVersionFallback fallback,
        bool enabled) =>
        new(
            intrinsics,
            candidates,
            new ByRefVersionWriter(new ByRefTestWriter(), new ByRefLoopCopyWriter(methods), fallback, new CounterInitialValueReader()),
            new ByRefLoopExitFinder(),
            new CilSlotLivenessAnalyzer(new SlotAccessReader()),
            enabled);
}
