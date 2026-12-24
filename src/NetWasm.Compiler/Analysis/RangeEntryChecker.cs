// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis;

// A range of instructions is entered from outside where a branch that is not in it lands on one that is.
internal sealed class RangeEntryChecker : IRangeEntryChecker
{
    public bool IsEnteredFromOutside(BranchLandings landings, int start, int end)
    {
        for (var index = start; index < end; index++)
        {
            if (landings.ByLanding.TryGetValue(index, out var branches))
            {
                foreach (var branch in branches)
                {
                    if (branch < start || branch >= end)
                    {
                        return true;
                    }
                }
            }
        }
        return false;
    }
}
