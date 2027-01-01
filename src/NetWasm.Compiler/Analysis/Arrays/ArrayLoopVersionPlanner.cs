// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Analysis.Arrays.LoopVersions;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Arrays;

// A counted loop whose body checks span indexes `start + index + k` against a length, as a span read at an offset
// within a chunk does, where start and the length stay put in the loop: start >= 0 and start + bound <= length,
// tested once before it, prove every one of those checks. Ranges lists each (start, length) pair to test; Checks are
// the branches they prove, and Entries the unconditional branches that enter the loop. No path from the loop's exits
// reads its index before writing it, so a copy may count with an index of its own. The loop starts on an empty stack: the
// test pushes as if nothing were held, and a failed one may call the method's loop twin and return.
//
// A check at `start + index + k`, with k below zero or past the lookahead, or at `start + index + k ± term`, where term
// also stays put in the loop, as a pixel's left neighbor is read at `start + index - 1` and the row above at
// `start + index - width`, is proven instead by an OffsetRange: start + initial + Low ± term >= 0 and
// start + bound + High - lookahead ± term <= length, tested once in 64 bits, bound the smallest and largest index
// every such check reads.
//
// A check at `index + k` alone, as a span is read at `values[index]` in a loop bounded by a count rather than by the
// span's length, is an OffsetRange with no start: bound + High - lookahead <= length proves it, and initial + Low is
// known not to be negative when it is planned.
//
// A check at a constant c >= 0, as `data[50]` reads one element every iteration, rides along with a loop versioned for
// its index's checks: (uint)Highest < (uint)length, tested once, proves every such check against that length
// (FixedRanges). A loop with no other check keeps them, as the null-check versioner keeps a loop that reads only fixed
// elements.
internal sealed record ArrayLoopVersion(
    ArrayLoopInduction Loop,
    ImmutableArray<(int Start, int Length)> Ranges,
    ImmutableHashSet<int> Checks,
    ImmutableArray<int> Entries)
{
    public ImmutableArray<ArrayLoopOffsetRange> OffsetRanges { get; init; } = [];

    public ImmutableArray<ArrayLoopFixedRange> FixedRanges { get; init; } = [];

    // The runs the test also proves free of address 0, and the reads in them the copy marks (ArrayLoopNonZeroReadFinder).
    public ArrayLoopNonZeroReads NonZeroReads { get; init; } = ArrayLoopNonZeroReads.None;
}

// The checks at start + index + k (± Term) for k from Low to High, against Length. Start is NoStart where the checks
// are at index + k.
internal sealed record ArrayLoopOffsetRange(int Start, int Length, int Low, int High, int? Term, bool TermNegated)
{
    public const int NoStart = -1;
}

// The checks at constants from 0 to Highest against Length.
internal sealed record ArrayLoopFixedRange(int Length, int Highest);

internal interface IArrayLoopVersionPlanner
{
    ImmutableArray<ArrayLoopVersion> Plan(ValidatedControlFlowGraph controlFlow);
}

internal sealed class ArrayLoopVersionPlanner : IArrayLoopVersionPlanner
{
    private readonly IArrayLoopInductionAnalyzer _induction;
    private readonly IAddressTakenLocalFinder _addresses;
    private readonly ILoopStoreCounter _stores;
    private readonly IDerivedSumReader _sums;
    private readonly ILoopCheckScanner _scanner;
    private readonly IIndexLivenessChecker _liveness;
    private readonly ILoopEntryBranchFinder _entries;
    private readonly IArrayLoopVersionBuilder _versions;

    public ArrayLoopVersionPlanner(
        IArrayLoopInductionAnalyzer induction,
        IAddressTakenLocalFinder addresses,
        ILoopStoreCounter stores,
        IDerivedSumReader sums,
        ILoopCheckScanner scanner,
        IIndexLivenessChecker liveness,
        ILoopEntryBranchFinder entries,
        IArrayLoopVersionBuilder versions)
    {
        _induction = induction ?? throw new ArgumentNullException(nameof(induction));
        _addresses = addresses ?? throw new ArgumentNullException(nameof(addresses));
        _stores = stores ?? throw new ArgumentNullException(nameof(stores));
        _sums = sums ?? throw new ArgumentNullException(nameof(sums));
        _scanner = scanner ?? throw new ArgumentNullException(nameof(scanner));
        _liveness = liveness ?? throw new ArgumentNullException(nameof(liveness));
        _entries = entries ?? throw new ArgumentNullException(nameof(entries));
        _versions = versions ?? throw new ArgumentNullException(nameof(versions));
    }

    public ImmutableArray<ArrayLoopVersion> Plan(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var loops = _induction.Analyze(controlFlow);
        if (loops.IsEmpty) return [];
        var graph = controlFlow.Graph;
        var exposed = _addresses.Find(graph.MethodBody);
        var versions = ImmutableArray.CreateBuilder<ArrayLoopVersion>();
        foreach (var loop in loops)
        {
            if (!loop.StartsOnEmptyStack) continue;
            var stored = _stores.Count(graph, loop);
            var changes = new LoopChanges(loop.IndexLocal, stored, exposed);
            var checks = _scanner.Scan(controlFlow, loop, changes, _sums.Read(controlFlow, loop, stored));
            if (checks.Checks.Count == 0 || _liveness.Check(graph, loop)) continue;
            if (_entries.Find(graph, loop) is not { } entries) continue;
            versions.Add(_versions.Build(controlFlow, loop, checks, entries, changes));
        }
        return versions.ToImmutable();
    }
}
