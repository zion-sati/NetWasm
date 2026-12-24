// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.Arrays.LoopVersions;

// `if ((uint)c >= (uint)length) throw` at a constant, as `data[50]` is read every iteration. Its read lies in the
// length's run too.
internal sealed class FixedCheckCollector : ILoopCheckCollector
{
    public bool Collect(LoopCheckCandidate candidate, LoopCheckSet checks)
    {
        if (!LoopCheckOperands.ComparesUnsignedInts(candidate) ||
            candidate.Origins[^2] is not { Local: null, Constant: true, Offset: >= 0 and var element } ||
            LoopCheckOperands.Length(candidate) is not { } length ||
            !candidate.Changes.LeavesAlone(length))
        {
            return false;
        }
        checks.Fix(candidate, length, element);
        return true;
    }
}
