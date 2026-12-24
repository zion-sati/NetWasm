// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal sealed class ReachedInstructionFinder : IReachedInstructionFinder
{
    public ReachedInstructions Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++) indices[instructions[index].Offset] = index;
        var reached = new bool[instructions.Length];
        var targets = new HashSet<int>();
        var pending = new Stack<int>();
        pending.Push(0);
        foreach (var region in body.ExceptionRegions)
        {
            foreach (var entry in (ReadOnlySpan<int?>)[region.TryOffset, region.HandlerOffset, region.FilterOffset])
            {
                if (entry is not int offset) continue;
                targets.Add(offset);
                pending.Push(indices[offset]);
            }
        }
        while (pending.TryPop(out var index))
        {
            for (; index < instructions.Length && !reached[index]; index++)
            {
                reached[index] = true;
                var instruction = instructions[index];
                if (instruction.Operand is CilOperand.BranchTarget branch)
                {
                    targets.Add(branch.Offset);
                    pending.Push(indices[branch.Offset]);
                }
                if (!ControlTransfers.FallsThrough(instruction)) break;
            }
        }
        return new(reached, targets);
    }
}
