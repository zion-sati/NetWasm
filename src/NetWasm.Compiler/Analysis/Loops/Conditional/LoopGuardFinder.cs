// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// A guard is a branch that ends the iteration or leaves the loop; a branch to a later place in the body, as a span index check
// makes, is left to the body parser. Every guard but the last ends the iteration where it does not hold. What follows the last
// either falls through to the loop's step, and then runs in matching iterations, or never reaches it, and then the first match
// leaves the loop. Of the branches in what falls through, the body parser takes only those around a span index check's throw.
internal sealed class LoopGuardFinder : ILoopGuardFinder
{
    public LoopGuards? Find(ElementwiseLoopHeader loop)
    {
        ArgumentNullException.ThrowIfNull(loop);
        var body = loop.Body;
        if (body.Length == 0) return null;
        var (first, step) = (body[0].Offset, body[^1].NextOffset);
        var end = body.Length;
        while (end > 0 && body[end - 1].Operation == CilOperation.Nop) end--;
        var guards = new List<LoopGuard>();
        for (var index = 0; index < end; index++)
        {
            if (!Branches(body[index].Operation)) continue;
            var target = ((CilOperand.BranchTarget)body[index].Operand).Offset;
            if (target >= first && target < step) continue;
            if (target != step)
            {
                // Taken out of the loop, with nothing else in the iteration; or by what a match runs.
                if (index == end - 1) return new LoopGuards([.. guards, new LoopGuard(index, Taken: true)], Exits: true);
                break;
            }
            guards.Add(new LoopGuard(index, Taken: false));
        }
        if (guards.Count == 0 || guards[^1].Branch == end - 1) return null;
        return new LoopGuards(guards, Leaves(body.AsSpan((guards[^1].Branch + 1)..end), first, step));
    }

    // The statements end by leaving the loop, and none of their branches goes back into it. This only tells a search from a
    // loop that goes on: a search's vector loop skips iterations that do not match and leaves the first match, and all it
    // runs, to the loop's own instructions, so nothing here can make it wrong.
    private static bool Leaves(ReadOnlySpan<CilInstruction> rest, int first, int step)
    {
        if (rest[^1].Operation is not (CilOperation.Return or CilOperation.Throw or CilOperation.Branch or CilOperation.Leave)) return false;
        foreach (var instruction in rest)
        {
            if (instruction.Operand is CilOperand.BranchTarget { Offset: var target } &&
                (target >= first && target < rest[0].Offset || target == step))
            {
                return false;
            }
        }
        return true;
    }

    private static bool Branches(CilOperation operation) =>
        operation is >= CilOperation.BranchIfTrue and <= CilOperation.BranchIfLessThanOrEqualUnsigned;
}
