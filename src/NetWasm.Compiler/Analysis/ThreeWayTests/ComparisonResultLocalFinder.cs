// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.ThreeWayTests;

// Whether the select really is a comparison's is for the rule that folds the tests to read (ThreeWayCompareTestFolder).
internal sealed class ComparisonResultLocalFinder : IComparisonResultLocalFinder
{
    public IReadOnlySet<int> Find(ImmutableArray<CilInstruction> instructions)
    {
        var results = new HashSet<int>();
        var others = new HashSet<int>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index] is not
                {
                    Operation: CilOperation.StoreLocal or CilOperation.LoadLocalAddress,
                    Operand: CilOperand.Index { Value: var local },
                } instruction)
            {
                continue;
            }
            // A store has the value it takes before it, so it is never the first instruction.
            if (instruction.Operation != CilOperation.StoreLocal || instructions[index - 1].Operation != CilOperation.Select ||
                !results.Add(local))
            {
                others.Add(local);
            }
        }
        results.ExceptWith(others);
        return results;
    }
}
