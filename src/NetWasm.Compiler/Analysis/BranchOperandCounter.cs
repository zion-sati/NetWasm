// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

internal sealed class BranchOperandCounter : IBranchOperandCounter
{
    public IReadOnlyDictionary<int, int> Count(ImmutableArray<CilInstruction> instructions)
    {
        var entries = new Dictionary<int, int>();
        foreach (var instruction in instructions)
        {
            foreach (var target in CilOperands.BranchTargets(instruction.Operand)) entries[target] = entries.GetValueOrDefault(target) + 1;
        }
        return entries;
    }
}
