// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Analysis.RepeatedTests;

// Equal values are equal with a sign and without; no other order says anything of the values read the other way.
internal sealed class TestImplication : ITestImplication
{
    public bool? Decide(BranchOrder earlier, bool earlierTaken, BranchOrder later)
    {
        var known = earlierTaken ? earlier.Taken : earlier.NotTaken;
        if (known != ValueOrder.Same && !earlier.IsEquality && !later.IsEquality && earlier.Unsigned != later.Unsigned) return null;
        return (known & later.NotTaken) == ValueOrder.None ? true
            : (known & later.Taken) == ValueOrder.None ? false
            : null;
    }
}
