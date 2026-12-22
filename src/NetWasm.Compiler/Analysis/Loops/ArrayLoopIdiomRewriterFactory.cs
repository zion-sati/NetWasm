// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops.ArrayIdioms;

namespace NetWasm.Compiler.Analysis.Loops;

internal static class ArrayLoopIdiomRewriterFactory
{
    public static IArrayLoopIdiomRewriter Create(IArrayLoopMethodResolver methods, bool enabled)
    {
        var starts = new LoopStartReader();
        var bounds = new IterationBoundsProver();
        return new ArrayLoopIdiomRewriter(
            new KnownArrayLengthFinder(),
            new BranchTargetFinder(),
            new BranchOperandCounter(),
            new ArrayLoopIdiomMatcher(
                new LoopBoundReader(),
                new CounterIncrementChecker(),
                new FillIdiomMatcher(methods, starts, bounds),
                new CopyIdiomMatcher(methods, starts, bounds)),
            new LoopReplacementBuilder(new SingleEntryChecker()),
            enabled);
    }
}
