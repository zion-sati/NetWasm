// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal static class ControlTargets
{
    // Every offset control reaches other than by falling through: branch targets and region entries (switches are
    // lowered when IL is decoded).
    public static HashSet<int> Of(CilMethodBody body)
    {
        var targets = new HashSet<int>();
        foreach (var instruction in body.Instructions)
        {
            if (instruction.Operand is CilOperand.BranchTarget branch) targets.Add(branch.Offset);
        }

        foreach (var region in body.ExceptionRegions)
        {
            targets.Add(region.TryOffset);
            targets.Add(region.HandlerOffset);
            if (region.FilterOffset is int filter) targets.Add(filter);
        }

        return targets;
    }

    // The instructions control reaches, from the entry and every region entry, and the offsets the branches among them
    // enter, besides the region entries: a branch in code control does not reach enters nothing. Null when a branch
    // names no instruction. Each instruction is visited once.
    public static (bool[] Reached, HashSet<int> Targets)? Reached(CilMethodBody body)
    {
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
                if (!indices.TryGetValue(offset, out var index)) return null;
                targets.Add(offset);
                pending.Push(index);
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
                    if (!indices.TryGetValue(branch.Offset, out var target)) return null;
                    targets.Add(branch.Offset);
                    pending.Push(target);
                }
                if (!FallsThrough(instruction)) break;
            }
        }
        return (reached, targets);
    }

    // Whether control goes on to the next instruction after this one.
    public static bool FallsThrough(CilInstruction instruction) =>
        instruction.Operation is not (CilOperation.Branch or CilOperation.Leave or CilOperation.Return or CilOperation.Throw or
            CilOperation.Rethrow or CilOperation.EndFinally or CilOperation.EndFilter);
}
