// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using NetWasm.Compiler.Analysis.NullChecks;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Loops;

internal static class LoopInvariantSlotPlannerFactory
{
    public static ILoopInvariantSlotPlanner Create(
        IControlFlowDominanceAnalyzer dominance,
        IStackValueOriginAnalysis origins,
        IObjectReferenceAccesses objectAccesses,
        ISlotDeclaredTypeReader slots,
        IObjectNullCheckPlanner? objects,
        IByRefNullCheckPlanner? addresses,
        Arrays.ILoopElementRangePlanner? ranges,
        int copyBudget) =>
        new LoopInvariantSlotPlanner(
            new JumpEnteredLoopFinder(),
            new UntestableSlotFinder(new AddressTakenVariableFinder()),
            new CheckedSlotAccessFinder(origins, objectAccesses, objects is not null, addresses is not null),
            new UnprovenSlotAccessFilter(objects, addresses),
            new SlotStoreFinder(),
            new LoopSlotSelector(),
            new InvariantSlotDescriber(slots),
            new StoreBlockIndexer(dominance),
            ranges,
            objects is not null || addresses is not null,
            copyBudget);
}
