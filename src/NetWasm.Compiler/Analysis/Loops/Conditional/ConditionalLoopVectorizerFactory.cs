// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Loops.Conditional.TopTested;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Analysis.Loops.SpanLengths;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// Composes the rewriter of loops with conditions.
internal static class ConditionalLoopVectorizerFactory
{
    public static ConditionalLoopVectorizer Create(
        IVectorLoopMethodResolver methods, ICalledMethodResolver calledMethods, IPureMathCallClassifier pureCalls, IIterationLimitReaderFactory limits,
        IFieldRepository fields, bool enabled)
    {
        ArgumentNullException.ThrowIfNull(methods);
        var comparisons = new LaneComparisonMethodSelector();
        var sums = new WideLaneSumEmitter(methods);
        var matching = new MatchingLanesEmitter(methods);
        var wideFolds = new WideLaneFoldEmitter(matching, sums);
        var starts = new LongSumStartEmitter();
        var additions = new AdditionMarker();
        var parser = new ElementwiseBodyParser(calledMethods, pureCalls);
        var lanes = new LaneFoldSelector(new ElementwiseLaneSupportDecider());
        var reads = new UncertainReadFinder();
        var tests = new ComparisonTestReader();
        var masks = new LaneMaskEmitter(methods, comparisons);
        var steps = new IntCounterStepReader();
        var counts = new FixedIterationCountReader();
        return new ConditionalLoopVectorizer(
            new LoopEntryBranchWriter(),
            [
                new BottomTestedLoopReader(new ElementwiseLoopHeaderReader(steps), counts),
                new TopTestedLoopReader(new LoopPathTracer(), new InvariantFieldLoadsFactory(fields), steps, counts),
            ],
            new GuardedBodyReaders(
            [
                new GuardedBodyReader(new LoopGuardFinder(), new GuardStatementWriter(new MergedConditionReader(tests, new GuardComparisonReader(tests))), additions, parser, reads, lanes),
                new UnguardedBodyReader(additions, parser, reads, lanes),
            ]),
            new SpanLengthsFactory(new SpanStoreReader(calledMethods), new AddressTakenVariableFinder()),
            new UncertainReadChecker(),
            new GuardedLoopPrefixEmitter(
                methods,
                new GuardedLoopEntryEmitter(),
                new LaneMatchBranchEmitter(methods, comparisons, masks),
                masks,
                new LaneFoldEmitter(
                    new CheckedLaneFoldEmitter(methods, matching, sums),
                    new CheckedLongLaneFoldEmitter(methods, matching, starts),
                    new CheckedWideLaneFoldEmitter(wideFolds, starts),
                    wideFolds,
                    new WrappingLaneFoldEmitter(methods, matching)),
                new LastIterationCopyEmitter(methods),
                new RemainingIterationsEmitter(methods, new ElementIndexMarker(methods), new ValueStartFinder(new StackEffectResolver(calledMethods)))),
            new IterationValuesFactory(new CilSlotLivenessAnalyzer(new SlotAccessReader())),
            limits,
            enabled);
    }
}
