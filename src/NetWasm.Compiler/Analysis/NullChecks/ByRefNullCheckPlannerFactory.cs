// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.NullChecks.ByRefs;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks;

internal static class ByRefNullCheckPlannerFactory
{
    public static IByRefNullCheckPlanner Create(
        IControlFlowDominanceAnalyzer dominance,
        IStackEffectResolver stackEffects,
        ICalledMethodResolver calledMethods,
        IRuntimeIntrinsicRegistry intrinsics,
        IIntegerRangeAnalysis ranges,
        IArrayIndexBoundsAnalysis bounds,
        int nativeIntegerSize)
    {
        var rooms = new StaticDataRoomReader();
        var nonNullSlots = new NonNullSlotRecorder();
        var intrinsicCalls = new IntrinsicCallReader(calledMethods, intrinsics);
        return new ByRefNullCheckPlanner(
            new ByRefMethodFactsReader(
                new AddressOffsetRangeFinder(rooms, intrinsicCalls, ranges), new ElementAddressBoundsFinder(intrinsicCalls, bounds)),
            new ByRefBlockEntryReader(),
            new ByRefBlockPlanner(
                new ByRefAccessRecorder(nonNullSlots),
                new ByRefStackTransfer(stackEffects, new SlotLoadReader(), new SlotStoreRecorder(nonNullSlots),
                    new AddressOriginReader(rooms, intrinsicCalls), new LinearResultReader(intrinsicCalls, nativeIntegerSize))),
            new DominatedAccessFinder(dominance), nonNullSlots);
    }
}
