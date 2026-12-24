// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Linq;
using NetWasm.Compiler.Analysis.Loops.Elementwise;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Loops.Conditional;

// The guard is the first branch that ends the iteration or leaves the loop; a branch to a later place in the body before it,
// as a span index check makes, is left to the body parser. What follows the guard either falls through to the loop's step,
// and then runs in matching iterations, or never reaches it, and then the first match leaves the loop. Of the branches in
// what falls through, the body parser takes only those around a span index check's throw.
internal sealed class LoopGuardFinder : ILoopGuardFinder
{
    public LoopGuard? Find(ElementwiseLoopHeader loop)
    {
        ArgumentNullException.ThrowIfNull(loop);
        var body = loop.Body;
        if (body.Length == 0) return null;
        var (first, step) = (body[0].Offset, body[^1].NextOffset);
        for (var index = 0; index < body.Length; index++)
        {
            if (!Branches(body[index].Operation)) continue;
            var target = ((CilOperand.BranchTarget)body[index].Operand).Offset;
            if (target >= first && target < step) continue;
            var end = body.Length;
            while (end > index + 1 && body[end - 1].Operation == CilOperation.Nop) end--;
            var rest = body.AsSpan(index + 1, end - index - 1);
            // Taken out of the loop, with nothing else in the iteration.
            if (target != step) return rest.IsEmpty ? new LoopGuard(index, Taken: true, Exits: true) : null;
            if (rest.IsEmpty) return null;
            return new LoopGuard(index, Taken: false, Exits: Leaves(rest, first, step));
        }
        return null;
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
