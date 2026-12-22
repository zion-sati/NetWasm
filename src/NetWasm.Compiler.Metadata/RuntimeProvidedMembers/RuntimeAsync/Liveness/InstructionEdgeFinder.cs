// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;

// Where the instructions themselves send control: on to the next, to a branch's target, and out of a finally or fault
// handler to every leave target.
internal sealed class InstructionEdgeFinder : IFlowEdgeFinder
{
    public IReadOnlyList<(int Source, int Target)> Find(CilMethodBody body, IReadOnlyDictionary<int, int> positions)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(positions);
        var count = body.Instructions.Length;
        var edges = new List<(int Source, int Target)>();
        for (var position = 0; position < count; position++)
        {
            var instruction = body.Instructions[position];
            if (CilControl.FallsThrough(instruction.Operation) && position + 1 < count) edges.Add((position, position + 1));
            if (instruction.Operand is CilOperand.BranchTarget branch && positions.TryGetValue(branch.Offset, out var target))
            {
                edges.Add((position, target));
                if (instruction.Operation == CilOperation.Leave) edges.Add((count, target));
            }
            if (instruction.Operation == CilOperation.EndFinally) edges.Add((position, count));
        }
        return edges;
    }
}
