// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

// Where every path to a join stores its value in the same local last, and leaves it on the stack, the join does so instead.
// A copy of the code after the join then stores the local itself, and may have one of its own for it.
internal sealed class JoinedStoreSinker(IBranchEntryCounter entries) : IMethodRewriteRule
{
    private readonly IBranchEntryCounter _entries = entries ?? throw new ArgumentNullException(nameof(entries));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var entered = _entries.Count(body);
        var branches = Enumerable.Range(0, instructions.Length).Where(index => instructions[index].Operation == CilOperation.Branch)
            .ToLookup(index => ((CilOperand.BranchTarget)instructions[index].Operand).Offset);
        List<CilInstruction>[]? replacements = null;
        var moved = new HashSet<int>();
        for (var join = 1; join < instructions.Length; join++)
        {
            var ways = branches[instructions[join].Offset].ToList();
            // A conditional branch leaves no place for a store, and a protected block is entered with nothing on the stack.
            if (ways.Count == 0 || ways.Count != entered[instructions[join].Offset]) continue;
            if (ControlTransfers.FallsThrough(instructions[join - 1])) ways.Add(join);
            if (ways.Count < 2) continue;
            var stored = ways.Select(way => way != join && entered.ContainsKey(instructions[way].Offset) ? null : LastStored(way)).ToArray();
            if (stored.Contains(null) || stored.Select(pair => instructions[pair!.Value.Store].Operand).Distinct().Count() != 1) continue;
            int[] places = [join, .. stored.SelectMany(static pair => new[] { pair!.Value.Store, pair.Value.Load })];
            if (places.Any(moved.Contains)) continue;
            moved.UnionWith(places);
            replacements ??= [.. instructions.Select(static instruction => new List<CilInstruction> { instruction })];
            foreach (var place in places.Skip(1)) replacements[place].Clear();
            replacements[join].InsertRange(0, [instructions[places[1]], instructions[places[2]]]);
        }
        return replacements is null ? body : RenumberedInstructions.Splice(body, replacements);

        // The store of a local and the load of it that run last before this place, whichever way leads there.
        (int Store, int Load)? LastStored(int way) =>
            Before(way) is { } load && instructions[load] is { Operation: CilOperation.LoadLocal, Operand: var local } && !entered.ContainsKey(instructions[load].Offset) &&
            Before(load) is { } store && instructions[store].Operation == CilOperation.StoreLocal && Equals(instructions[store].Operand, local)
                ? (store, load)
                : null;

        // The instruction before this one, past what does nothing, if no other way leads to what that is.
        int? Before(int place)
        {
            for (var index = place - 1; index >= 0; index--)
            {
                if (instructions[index].Operation != CilOperation.Nop) return index;
                if (entered.ContainsKey(instructions[index].Offset)) return null;
            }
            return null;
        }
    }
}
