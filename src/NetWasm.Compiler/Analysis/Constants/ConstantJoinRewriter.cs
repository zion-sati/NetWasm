// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

// A join every path enters with the same constant on top of the stack: the instruction before it pushes the constant
// and falls in, and each branch to it is a br right after a push of the same constant, as C#'s `c ? 0 : 0` compiles once
// a fold has made both arms constant (`x is { Count: > 0 }` with the count folded to 0). The branches go to the push
// that falls in instead, and their own pushes become nops, so the constant and the code after the join share a block
// and the block's folds (ConstantBranchRewriter) see it: a comparison with it, a branch on it, a return of it.
// A branch that is itself a branch target is left alone (a path may reach it without the push before it), and so is a
// join any other kind of branch or a region entry reaches (switches are lowered when IL is decoded).
internal sealed class ConstantJoinRewriter : IMethodRewriteRule
{
    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        // Most bodies have no br right after a constant push; they cost one pass and no maps.
        var candidate = false;
        for (var position = 1; position < instructions.Length && !candidate; position++)
        {
            candidate = instructions[position].Operation == CilOperation.Branch && IsConstant(instructions[position - 1]);
        }
        if (!candidate) return body;
        var index = new Dictionary<int, int>(instructions.Length);
        for (var position = 0; position < instructions.Length; position++) index[instructions[position].Offset] = position;
        // Every instruction any branch or region entry names, and the unconditional branches to each.
        var entered = body.ExceptionRegions
            .SelectMany(static region => new[] { region.TryOffset, region.HandlerOffset, region.FilterOffset ?? -1 })
            .ToHashSet();
        var otherwiseEntered = new HashSet<int>(entered);
        var branches = new Dictionary<int, List<int>>();
        for (var position = 0; position < instructions.Length; position++)
        {
            switch (instructions[position])
            {
                case { Operation: CilOperation.Branch, Operand: CilOperand.BranchTarget { Offset: var target } }:
                    entered.Add(target);
                    if (!branches.TryGetValue(target, out var list)) branches[target] = list = [];
                    list.Add(position);
                    break;
                case { Operand: CilOperand.BranchTarget { Offset: var target } }:
                    entered.Add(target);
                    otherwiseEntered.Add(target);
                    break;
            }
        }
        CilInstruction[]? rewritten = null;
        foreach (var (target, sources) in branches)
        {
            // Every branch names an instruction (IControlTargetFinder).
            var join = index[target];
            if (otherwiseEntered.Contains(target) || join == 0) continue;
            var fallIn = instructions[join - 1];
            if (!IsConstant(fallIn)) continue;
            // A br any branch enters may be reached without its push; the join itself is entered, so no br at the
            // join is a source, and no two rewrites share an instruction: a source's push is followed by a br nothing
            // enters, never by a join.
            if (!sources.All(source => source > 0 && !entered.Contains(instructions[source].Offset) &&
                    instructions[source - 1].Operation == fallIn.Operation && instructions[source - 1].Operand == fallIn.Operand))
            {
                continue;
            }
            rewritten ??= [.. instructions];
            foreach (var source in sources)
            {
                rewritten[source] = rewritten[source] with { Operand = new CilOperand.BranchTarget(fallIn.Offset) };
                rewritten[source - 1] = rewritten[source - 1] with { Operation = CilOperation.Nop, Operand = new CilOperand.None() };
            }
        }
        return rewritten is null ? body : body with { Instructions = [.. rewritten] };
    }

    private static bool IsConstant(CilInstruction instruction) =>
        instruction.Operation is CilOperation.LoadNull ||
        instruction is { Operation: CilOperation.LoadInt32, Operand: CilOperand.ConstantI4 };
}
