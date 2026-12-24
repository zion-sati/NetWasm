// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A br right after a push of a constant, to a brtrue or brfalse: on that path the branch reads the constant, so the br
// goes where the branch would send it and the push becomes a nop. C# compiles `a || b` into a value to `a ? 1 : b`, so
// once a fold makes b a constant (an unwritten field's default), `if (a || b)` is a br carrying that constant into the
// branch that tests the joined value, where no fold of a single block sees it. Each br is threaded on its own, so the
// other paths into the branch keep it. A br that is itself a branch target is left alone (a path may reach it without
// the push before it). A br and its target share a protected region, as do a branch and its target. The code after a
// branch may start a try, which is entered only by falling into it, so a br the test would send there stays.
internal sealed class ConstantBranchThreader(IBranchTargetFinder branchTargets) : IMethodRewriteRule
{
    private readonly IBranchTargetFinder _branchTargets = branchTargets ?? throw new ArgumentNullException(nameof(branchTargets));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        // Most bodies have no br right after a constant push; they cost one pass and no maps.
        var candidate = false;
        for (var position = 1; position < instructions.Length && !candidate; position++)
        {
            candidate = instructions[position].Operation == CilOperation.Branch && Constant(instructions[position - 1]) is not null;
        }
        if (!candidate) return body;
        var index = new Dictionary<int, int>(instructions.Length);
        var entered = _branchTargets.Find(instructions);
        for (var position = 0; position < instructions.Length; position++)
        {
            index[instructions[position].Offset] = position;
        }
        CilInstruction[]? rewritten = null;
        for (var position = 1; position < instructions.Length; position++)
        {
            if (instructions[position] is not { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var join } } ||
                Constant(instructions[position - 1]) is not { } value || entered.Contains(instructions[position].Offset))
            {
                continue;
            }
            // Every branch names an instruction (IControlTargetFinder), and a conditional branch falls through to the next.
            var test = instructions[index[join]];
            if (test is not { Operation: CilOperation.BranchIfTrue or CilOperation.BranchIfFalse, Operand: CilOperand.BranchTarget { Offset: var taken } })
            {
                continue;
            }
            var goes = (value != 0) == (test.Operation == CilOperation.BranchIfTrue);
            var lands = goes ? taken : instructions[index[join] + 1].Offset;
            if (!goes && body.ExceptionRegions.Any(region => region.TryOffset == lands)) continue;
            rewritten ??= [.. instructions];
            rewritten[position] = rewritten[position] with
            {
                Operand = new CilOperand.BranchTarget(lands),
            };
            rewritten[position - 1] = rewritten[position - 1] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
        }
        return rewritten is null ? body : body with { Instructions = [.. rewritten] };
    }

    // The value a brtrue or brfalse reads from the push: an int32 constant, or 0 for a null.
    private static int? Constant(CilInstruction instruction) => instruction switch
    {
        { Operation: CilOperation.LoadNull } => 0,
        { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 { Value: var value } } => value,
        _ => null,
    };
}
