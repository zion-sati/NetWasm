// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Allocations.BoxedLocals;

// Where every path to a join stores its value to one local and loads it back, the join does both instead, once. What it does with
// the value next then stands right after the store. Only for a reference: a store to a local of a number may convert the value, so the
// paths would meet with numbers of different types.
internal sealed class JoinedCopyRewriter(IBranchEntryCounter entries) : IMethodRewriteRule
{
    private readonly IBranchEntryCounter _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var code = body.Instructions;
        var entered = _entries.Count(body);
        List<CilInstruction>[]? replacements = null;
        foreach (var ways in Enumerable.Range(0, code.Length).Where(index => code[index].Operation == CilOperation.Branch && Copies(index))
            .GroupBy(index => ((CilOperand.BranchTarget)code[index].Operand).Offset))
        {
            // Anything else that enters the join counts too: a conditional branch, or the bounds of a protected block.
            if (ways.Count() != entered[ways.Key]) continue;
            var join = CilInstructionIndex.At(code, ways.Key);
            var all = join > 0 && ControlTransfers.FallsThrough(code[join - 1]) ? ways.Append(join).ToArray() : ways.ToArray();
            if (all.Length < 2 || !all.All(way => Copies(way) && Equals(code[way - 1].Operand, code[all[0] - 1].Operand))) continue;
            replacements ??= [.. code.Select(static instruction => new List<CilInstruction> { instruction })];
            foreach (var way in all)
            {
                replacements[way - 2].Remove(code[way - 2]);
                replacements[way - 1].Remove(code[way - 1]);
            }

            replacements[join].InsertRange(0, [code[all[0] - 2], code[all[0] - 1]]);
        }

        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);

        // stloc x; ldloc x, and then this way to the join.
        bool Copies(int way) =>
            way > 1 && code[way - 2] is { Operation: CilOperation.StoreLocal, Operand: CilOperand.Index { Value: var local } } &&
            body.Locals[local] == CliValueKind.ManagedReference && code[way - 1].Operation == CilOperation.LoadLocal && Equals(code[way - 2].Operand, code[way - 1].Operand) &&
            !entered.ContainsKey(code[way - 1].Offset) && (code[way].Operation != CilOperation.Branch || !entered.ContainsKey(code[way].Offset));
    }
}
