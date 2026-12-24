// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;

internal static class GuardedElementAccessFinderFactory
{
    public static IGuardedElementAccessFinder Create(ICalledMethodResolver calledMethods, IControlFlowDominanceAnalyzer dominance)
    {
        ArgumentNullException.ThrowIfNull(calledMethods);
        ArgumentNullException.ThrowIfNull(dominance);
        var stores = new StoredSlotReader(new SlotAccessReader());
        var slots = new HeldSlotsReader(new StackValueOriginAnalysis(), stores, new AddressTakenVariableFinder());
        var held = new HeldSlotResolver();
        return new GuardedElementAccessFinder(slots, new SlotElementAccessReader(held), new ArrayIndexBoundsAnalysis(
            new SignedLengthGuardFinder(
                new SignedLengthGuardReader(slots, held, new ArrayLengthLocalFinder(held), new LengthBoundReader(held), dominance),
                IntegerRangeAnalysisFactory.Create(new StackEffectResolver(calledMethods), ArrayLengthRanges.Instance)),
            new ArrayIndexBoundSolver(stores),
            new ArrayIndexBoundProjector(stores)));
    }
}
