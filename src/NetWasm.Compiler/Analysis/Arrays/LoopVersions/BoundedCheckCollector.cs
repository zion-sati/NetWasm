// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

// Any other check against a length the loop leaves alone, as `table[values[index] & 255]` checks an index read from
// memory: the copy still makes it, so its read lies in the length's run too.
internal sealed class BoundedCheckCollector : ILoopCheckCollector
{
    public bool Collect(LoopCheckCandidate candidate, LoopCheckSet checks)
    {
        if (!LoopCheckOperands.ComparesUnsignedInts(candidate) ||
            LoopCheckOperands.Length(candidate) is not { } length ||
            !candidate.Changes.LeavesAlone(length))
        {
            return false;
        }
        checks.Test(candidate, length);
        return true;
    }
}
