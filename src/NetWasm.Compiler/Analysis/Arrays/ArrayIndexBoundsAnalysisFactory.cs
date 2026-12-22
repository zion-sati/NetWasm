// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// The bounds analysis composed of its actors.
internal static class ArrayIndexBoundsAnalysisFactory
{
    public static IArrayIndexBoundsAnalysis Create(IStackEffectResolver stackEffects)
    {
        ArgumentNullException.ThrowIfNull(stackEffects);
        var stores = new StoredSlotReader(new SlotAccessReader());
        return new ArrayIndexBoundsAnalysis(
            new ArrayIndexGuardFinder(new ArrayIndexGuardReader(new ArrayStackValueReader(stackEffects, new SlotAccessReader())), new AddressTakenVariableFinder()),
            new ArrayIndexBoundSolver(stores),
            new ArrayIndexBoundProjector(stores));
    }
}
