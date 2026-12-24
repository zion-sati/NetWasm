// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.NullChecks.Receivers;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.NullChecks;

internal static class ConstructedReceiverPlannerFactory
{
    public static IConstructedReceiverPlanner Create(
        IControlFlowDominanceAnalyzer dominance,
        IStackEffectResolver stackEffects,
        ICalledMethodResolver calledMethods) =>
        new ConstructedReceiverPlanner(
            new ReceiverSlotScanner(new AddressTakenVariableFinder()),
            new ReceiverBlockOrderer(),
            new ReceiverBlockScanner(new EntryOriginMerger(), new ReceiverDepthReader(calledMethods),
                new OriginTransfer(stackEffects, calledMethods)),
            new DominatingStoreProver(dominance));
}
