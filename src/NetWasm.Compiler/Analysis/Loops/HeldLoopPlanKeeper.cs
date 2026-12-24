// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Analysis.Loops;

// A copied loop holds its loops unversioned (LoopInvariantSlotVersioner), so where a loop it holds tests a slot its
// test does not, such as a local the enclosing loop stores, the enclosing loop leaves the plan and the loops it holds
// keep theirs: without its own test, every access through that slot in the held loop checks it on every iteration. A
// held loop whose slots the enclosing test covers rides along in the copy with its null checks proven and its element
// ranges unproven: a test of its ranges would run at each of its entries, where the enclosing loop's runs once for all
// of them. A loop whose held loops keep a plan of their own is left in turn. The plan is the planner's otherwise
// (Decorator).
internal sealed class HeldLoopPlanKeeper(ILoopInvariantSlotPlanner planner) : ILoopInvariantSlotPlanner
{
    private readonly ILoopInvariantSlotPlanner _planner = planner ?? throw new ArgumentNullException(nameof(planner));

    public ImmutableArray<InvariantSlotLoop> Plan(ValidatedControlFlowGraph controlFlow)
    {
        var loops = _planner.Plan(controlFlow);
        if (loops.Length < 2) return loops;

        // Enclosing loops before the loops they hold; loops nest or keep apart.
        var ordered = loops.OrderBy(static loop => loop.Head).ThenByDescending(static loop => loop.Back).ToArray();
        var parents = new int[ordered.Length];
        var open = new Stack<int>();
        for (var i = 0; i < ordered.Length; i++)
        {
            while (open.Count > 0 && ordered[open.Peek()].Back < ordered[i].Head) open.Pop();
            parents[i] = open.Count > 0 ? open.Peek() : -1;
            open.Push(i);
        }
        // Held loops before the loops holding them: a loop keeps its place where each loop it holds keeps its own and
        // its plan covers that one's.
        var kept = Enumerable.Repeat(true, ordered.Length).ToArray();
        var slots = new HashSet<(bool IsArgument, int Index)>?[ordered.Length];
        for (var i = ordered.Length - 1; i >= 0; i--)
        {
            var parent = parents[i];
            if (parent < 0 || !kept[parent]) continue;
            slots[parent] ??= [.. ordered[parent].Slots.Select(static slot => (slot.IsArgument, slot.Index))];
            if (!kept[i] || !ordered[i].Slots.All(slot => slots[parent]!.Contains((slot.IsArgument, slot.Index)))) kept[parent] = false;
        }
        return kept.All(static keep => keep) ? loops : [.. ordered.Where((_, i) => kept[i])];
    }
}
