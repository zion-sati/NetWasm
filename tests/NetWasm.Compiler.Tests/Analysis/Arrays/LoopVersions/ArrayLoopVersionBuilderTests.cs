// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Arrays;
using NetWasm.Compiler.Analysis.Arrays.LoopVersions;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions.LoopVersionFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Arrays.LoopVersions;

public sealed class ArrayLoopVersionBuilderTests
{
    private static LoopCheckSet Checks()
    {
        var set = new LoopCheckSet();
        set.Ranges.Add((2, 1));
        set.Ranges.Add((1, 3));
        set.Ranges.Add((1, 2));
        set.Checks.Add(7);
        set.FixedChecks.Add(9);
        set.Widen((2, 3, null, false), 4);
        set.Widen((1, 3, 6, true), 1);
        set.Widen((1, 3, 6, false), 2);
        set.Widen((1, 3, null, false), 3);
        set.Widen((1, 2, null, false), 0);
        set.FixedRanges[5] = 8;
        set.FixedRanges[4] = 2;
        return set;
    }

    private static ArrayLoopVersion Build(IArrayLoopNonZeroReadFinder? finder, LoopCheckSet checks)
    {
        var flow = Flow(SpanRead());
        return new ArrayLoopVersionBuilder(finder).Build(flow, SpanLoop(flow), checks, [2], Changes());
    }

    [Fact]
    public void KeepsTheLoopItVersions()
    {
        var flow = Flow(SpanRead());
        var loop = SpanLoop(flow);

        Assert.Same(loop, new ArrayLoopVersionBuilder(null).Build(flow, loop, Checks(), [2], Changes()).Loop);
    }

    [Fact]
    public void PutsTheRangesInAFixedOrder()
    {
        var version = Build(null, Checks());

        Assert.Equal([(1, 2), (1, 3), (2, 1)], version.Ranges);
        Assert.Equal([7, 9], version.Checks.Order());
        Assert.Equal(2, Assert.Single(version.Entries));
        Assert.Equal(
            [(1, 2, (int?)null, false), (1, 3, null, false), (1, 3, 6, false), (1, 3, 6, true), (2, 3, null, false)],
            version.OffsetRanges.Select(range => (range.Start, range.Length, range.Term, range.TermNegated)));
        Assert.Equal([new ArrayLoopFixedRange(4, 2), new ArrayLoopFixedRange(5, 8)], version.FixedRanges);
        Assert.Same(ArrayLoopNonZeroReads.None, version.NonZeroReads);
    }

    [Fact]
    public void PlansTheReadsThatSkipTheirNullChecks()
    {
        var finder = new FakeFinder();
        var checks = Checks();

        var version = Build(finder, checks);

        Assert.Same(finder.Result, version.NonZeroReads);
        Assert.Same(checks.Tested, finder.Checks);
    }

    private sealed class FakeFinder : IArrayLoopNonZeroReadFinder
    {
        public ArrayLoopNonZeroReads Result { get; } = ArrayLoopNonZeroReads.None with { };

        public IReadOnlyDictionary<int, ArrayLoopCheck>? Checks { get; private set; }

        public ArrayLoopNonZeroReads Find(
            ValidatedControlFlowGraph controlFlow,
            ArrayLoopInduction loop,
            IReadOnlyDictionary<int, ArrayLoopCheck> checks,
            Func<int, bool> invariant)
        {
            Checks = checks;
            return Result;
        }
    }
}
