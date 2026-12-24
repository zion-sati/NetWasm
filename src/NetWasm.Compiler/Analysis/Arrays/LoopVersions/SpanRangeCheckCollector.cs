// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

// `if ((uint)(start + index + k) >= (uint)length) throw`, a span indexer's check: the run (start, length) proves it for
// k within the lookahead, and an offset range for any other k, or with a term the loop leaves alone.
internal sealed class SpanRangeCheckCollector : ILoopCheckCollector
{
    public bool Collect(LoopCheckCandidate candidate, LoopCheckSet checks)
    {
        var loop = candidate.Loop;
        // A compare branch has its two operands on the stack, whose origins follow it.
        if (!LoopCheckOperands.ComparesInts(candidate) ||
            candidate.Origins[^2] is not { Local: { } first, Base: { } second, Offset: var added } checkedIndex ||
            (first == loop.IndexLocal ? second : second == loop.IndexLocal ? first : -1) is not (>= 0 and var start) ||
            !candidate.Changes.LeavesAlone(start) ||
            LoopCheckOperands.Length(candidate) is not { } length ||
            length == start || !candidate.Changes.LeavesAlone(length))
        {
            return false;
        }
        if (checkedIndex.Term is null && added >= 0 && added <= loop.Lookahead)
        {
            checks.Ranges.Add((start, length));
            checks.Prove(candidate, length);
        }
        else if (checkedIndex.Term is not { } term ||
                 term != loop.IndexLocal && term != start && term != length && candidate.Changes.LeavesAlone(term))
        {
            checks.Widen((start, length, checkedIndex.Term, checkedIndex.TermNegated), added);
            checks.Prove(candidate, length);
        }
        return true;
    }
}
