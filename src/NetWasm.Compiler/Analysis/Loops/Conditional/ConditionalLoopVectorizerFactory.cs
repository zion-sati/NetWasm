// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Loops.Conditional.TopTested;
using NetWasm.Compiler.Analysis.Loops.Elementwise;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// Composes the rewriter of loops with one condition.
internal static class ConditionalLoopVectorizerFactory
{
    public static ConditionalLoopVectorizer Create(
        IVectorLoopMethodResolver methods, ICalledMethodResolver calledMethods, IPureMathCallClassifier pureCalls, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(methods);
        var comparisons = new LaneComparisonMethodSelector();
        var sums = new WideLaneSumEmitter(methods);
        return new ConditionalLoopVectorizer(
            [new BottomTestedLoopReader(new ElementwiseLoopHeaderReader(), new FixedIterationCountReader()), new TopTestedLoopReader(new LoopPathTracer(), new InvariantFieldLoadsFactory())],
            new GuardedBodyReader(
                new LoopGuardFinder(),
                new GuardComparisonReader(),
                new ElementwiseBodyParser(calledMethods, pureCalls),
                new ElementwiseLaneSupportDecider()),
            new GuardedLoopPrefixEmitter(
                methods,
                new GuardedLoopEntryEmitter(),
                new LaneMatchBranchEmitter(methods, comparisons),
                new LaneMaskEmitter(methods, comparisons),
                new LaneFoldEmitter(new CheckedLaneFoldEmitter(methods, sums), new WideLaneFoldEmitter(methods, sums), new WrappingLaneFoldEmitter(methods)),
                new LastIterationCopyEmitter(methods),
                new RemainingIterationsEmitter(methods, new ElementIndexMarker(methods), new ValueStartFinder(new StackEffectResolver(calledMethods)))),
            new IterationValuesFactory(new CilSlotLivenessAnalyzer(new SlotAccessReader())),
            enabled);
    }
}
