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
// local the loop never writes, whose fields they read ahead of it. A local some path reads before its load keeps it: that
// path reads null there.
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
        var looped = found.Where(load => earliest[load.End] <= instructions[load.Start].Offset)
            .Select(static load => (IsArgument: false, Index: load.Local)).ToHashSet();
        if (looped.Count == 0) return body;
        var indices = Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset);
        var live = _liveness.Analyze(instructions, indices, looped);
        var entry = new List<CilInstruction>();
        var replacements = instructions.Select(static instruction => new List<CilInstruction> { instruction }).ToArray();
        foreach (var local in found.GroupBy(static load => load.Local))
        {
            if (!looped.Contains((false, local.Key)) || live.IsLive((false, local.Key), 0)) continue;
            var first = local.First();
            entry.AddRange(instructions[first.Start..(first.End + 1)].Where(static instruction => instruction.Operation != CilOperation.Nop));
            foreach (var load in local)
            {
                for (var index = load.Start; index <= load.End; index++) replacements[index] = [];
            }
        }
        return entry.Count == 0 ? body : RenumberedInstructions.Splice(body, replacements, entry);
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
