// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.GuardedDivisors;

using Slot = (bool Argument, int Index);

internal sealed class GuardTestFinder(ISlotAccessReader slots) : IGuardTestFinder
{
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public Dictionary<int, Slot> Find(
        ControlFlowGraph graph, DominatorTree tree, DominatorNumbering numbering, Dictionary<Slot, List<int>?> stores)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(tree);
        ArgumentNullException.ThrowIfNull(numbering);
        ArgumentNullException.ThrowIfNull(stores);
        var tests = new Dictionary<int, Slot>();
        foreach (var block in numbering.Enter.Keys)
        {
            var instructions = graph.Blocks[block].Instructions;
            if (instructions.Length < 2 || instructions[^1].Operation is not (CilOperation.BranchIfTrue or CilOperation.BranchIfFalse) ||
                _slots.Read(instructions[^2]) is not { Kind: SlotAccessKind.Load, Slot: var slot })
            {
                continue;
            }
            var (taken, notTaken) = graph.GetConditionalTargets(block);
            var nonZero = instructions[^1].Operation == CilOperation.BranchIfTrue ? taken : notTaken;
            if (taken == notTaken || graph.Predecessors[nonZero] is not [var only] || only != block ||
                tree.ImmediateDominator(nonZero) != block)
            {
                continue;
            }
            if (stores.TryGetValue(slot, out var places) &&
                (places is null || StoresWithin(places, numbering.Enter[nonZero], numbering.Exit[nonZero])))
            {
                continue;
            }
            tests[nonZero] = slot;
        }
        return tests;
    }

    // Whether a sorted list of places holds one from first to last.
    private static bool StoresWithin(List<int> places, int first, int last)
    {
        var index = places.BinarySearch(first);
        if (index < 0) index = ~index;
        return index < places.Count && places[index] <= last;
    }
}
