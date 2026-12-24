// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.GuardedDivisors;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis;

internal static class GuardedDivisorProverFactory
{
    public static IGuardedDivisorProver Create(IControlFlowDominanceAnalyzer dominance)
    {
        ArgumentNullException.ThrowIfNull(dominance);
        var slots = new SlotAccessReader();
        return new GuardedDivisorProver(
            dominance,
            new DominatorTreeNumberer(),
            new SlotStoreFinder(slots, new HandlerBlockFinder()),
            new GuardTestFinder(slots),
            new GuardedCheckFinder(slots));
    }
}
