// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.DelegateTargets;

// A loop that calls a known delegate loads the delegate's target in every iteration. The load cannot fail and always finds
// the same object (DelegateTargetLoadFinder), so the method loads it once, on entry, and the rules for loops then find a
// local the loop never writes, whose fields they read ahead of it. Every inlined call has a local of its own for the target;
// those that hold the same delegate's become one. A local some path reads before its load keeps it: that path reads null
// there.
internal sealed class DelegateTargetHoister(IDelegateTargetLoadFinder loads, ICilSlotLivenessAnalyzer liveness, bool enabled) : IMethodRewriteRule
{
    private readonly IDelegateTargetLoadFinder _loads = loads ?? throw new ArgumentNullException(nameof(loads));
    private readonly ICilSlotLivenessAnalyzer _liveness = liveness ?? throw new ArgumentNullException(nameof(liveness));

    public CilMethodBody Rewrite(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        // The liveness does not follow protected regions.
        if (!enabled || !body.ExceptionRegions.IsEmpty) return body;
        var found = _loads.Find(body);
        if (found.IsEmpty) return body;
        var instructions = body.Instructions;
        var earliest = EarliestLaterTargets(instructions);
        var looped = found.Where(load => earliest[load.Store] <= instructions[load.Start].Offset)
            .Select(static load => (IsArgument: false, Index: load.Local)).ToHashSet();
        if (looped.Count == 0) return body;
        var indices = Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset);
        var live = _liveness.Analyze(instructions, indices, looped);
        var entry = new List<CilInstruction>();
        var replacements = instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        var holders = new Dictionary<int, int>();
        foreach (var held in found.Where(load => looped.Contains((false, load.Local)) && !live.IsLive((false, load.Local), 0))
            .GroupBy(load => (load.Argument, body.LocalSignatureTypes[load.Local])))
        {
            var first = held.First();
            entry.AddRange([instructions[first.Start], instructions[first.Read], instructions[first.Store]]);
            foreach (var load in held)
            {
                replacements[load.Start] = replacements[load.Read] = replacements[load.Store] = [];
                holders[load.Local] = first.Local;
            }
        }
        if (entry.Count == 0) return body;
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index] is { Operation: CilOperation.LoadLocal, Operand: CilOperand.Index { Value: var local } } &&
                holders.TryGetValue(local, out var holder) && holder != local)
            {
                replacements[index] = [instructions[index] with { Operand = new CilOperand.Index(holder) }];
            }
        }
        return RenumberedInstructions.Splice(body, replacements, entry);
    }

    // For each instruction, the lowest offset a branch after it goes to: one at or before the instruction makes a loop
    // around it.
    private static int[] EarliestLaterTargets(ImmutableArray<CilInstruction> instructions)
    {
        var earliest = new int[instructions.Length];
        var lowest = int.MaxValue;
        for (var index = instructions.Length - 1; index >= 0; index--)
        {
            earliest[index] = lowest;
            if (instructions[index].Operand is CilOperand.BranchTarget { Offset: var target }) lowest = Math.Min(lowest, target);
        }
        return earliest;
    }
}
