// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

// `if ((uint)(index + k) >= (uint)length) throw` against a length that is not the loop's bound: the bound's own checks
// need no copy, and no test passes where the bound is the length and k is past the lookahead.
internal sealed class CounterCheckCollector : ILoopCheckCollector
{
    public bool Collect(LoopCheckCandidate candidate, LoopCheckSet checks)
    {
        var loop = candidate.Loop;
        if (!LoopCheckOperands.ComparesInts(candidate) ||
            candidate.Origins[^2] is not { Local: { } counter, Base: null, Constant: false, Length: false, Offset: var ahead } ||
            counter != loop.IndexLocal || (long)loop.Initial + ahead < 0 ||
            LoopCheckOperands.Length(candidate) is not { } measured ||
            measured == loop.LengthLocal || !candidate.Changes.LeavesAlone(measured))
        {
            return false;
        }
        checks.Widen((ArrayLoopOffsetRange.NoStart, measured, null, false), ahead);
        checks.Prove(candidate, measured);
        return true;
    }
}
