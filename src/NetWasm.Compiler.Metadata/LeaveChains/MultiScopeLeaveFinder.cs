// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal sealed class MultiScopeLeaveFinder : IMultiScopeLeaveFinder
{
    public IReadOnlyDictionary<int, LeaveExit> Find(ImmutableArray<CilInstruction> instructions, ExceptionScopes scopes, int[] innermost)
    {
        var exits = new Dictionary<int, LeaveExit>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index] is not { Operation: CilOperation.Leave, Operand: CilOperand.BranchTarget { Offset: var leaveTarget } })
            {
                continue;
            }
            var exited = new List<int>();
            for (var scope = innermost[index]; scope >= 0 && !scopes.Ranges[scope].Contains(leaveTarget); scope = scopes.Parents[scope])
            {
                exited.Add(scope);
            }
            if (exited.Count >= 2) exits.Add(index, new LeaveExit(exited, leaveTarget));
        }
        return exits;
    }
}
