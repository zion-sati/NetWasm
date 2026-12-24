// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

// A builder with a non-zero read finder also plans the runs whose test lets the copy's reads skip their null checks.
internal sealed class ArrayLoopVersionBuilder(IArrayLoopNonZeroReadFinder? nonZeroReads = null) : IArrayLoopVersionBuilder
{
    public ArrayLoopVersion Build(
        ValidatedControlFlowGraph controlFlow,
        ArrayLoopInduction loop,
        LoopCheckSet checks,
        ImmutableArray<int> entries,
        LoopChanges changes) =>
        new(loop, [.. checks.Ranges.OrderBy(range => range.Start).ThenBy(range => range.Length)],
            [.. checks.Checks, .. checks.FixedChecks], entries)
        {
            OffsetRanges =
            [
                .. checks.OffsetRanges
                    .Select(pair => new ArrayLoopOffsetRange(pair.Key.Start, pair.Key.Length, pair.Value.Low,
                        pair.Value.High, pair.Key.Term, pair.Key.TermNegated))
                    .OrderBy(range => range.Start).ThenBy(range => range.Length)
                    .ThenBy(range => range.Term ?? -1).ThenBy(range => range.TermNegated),
            ],
            FixedRanges =
                [.. checks.FixedRanges.OrderBy(pair => pair.Key).Select(pair => new ArrayLoopFixedRange(pair.Key, pair.Value))],
            NonZeroReads = nonZeroReads?.Find(controlFlow, loop, checks.Tested, changes.LeavesAlone) ?? ArrayLoopNonZeroReads.None,
        };
}
