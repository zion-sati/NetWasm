// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

internal sealed class ByRefLoopExitFinder : IByRefLoopExitFinder
{
    public List<int> Find(ImmutableArray<CilInstruction> instructions, Dictionary<int, int> indices, int head, int back)
    {
        var exits = new List<int> { back + 1 };
        for (var index = head; index <= back; index++)
        {
            if (instructions[index].Operand is CilOperand.BranchTarget { Offset: var target } &&
                indices[target] is var destination && (destination < head || destination > back))
            {
                exits.Add(destination);
            }
        }
        return exits;
    }
}
