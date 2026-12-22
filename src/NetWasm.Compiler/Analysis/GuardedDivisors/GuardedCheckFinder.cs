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

// A second walk of the dominator tree keeps count of the tests on the path: entering a block counts its test, and leaving
// it, after its subtree, uncounts it. A check whose divisor the instruction before it loads is proven while a test of that
// slot is counted.
internal sealed class GuardedCheckFinder(ISlotAccessReader slots) : IGuardedCheckFinder
{
    private readonly ISlotAccessReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));

    public ImmutableHashSet<int> Find(
        ControlFlowGraph graph, DominatorNumbering numbering, Dictionary<int, Slot> tests, IReadOnlySet<int> checks)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(numbering);
        ArgumentNullException.ThrowIfNull(tests);
        ArgumentNullException.ThrowIfNull(checks);
        var proven = ImmutableHashSet.CreateBuilder<int>();
        var active = new Dictionary<Slot, int>();
        var walk = new Stack<(int Block, bool Leaving)>();
        foreach (var root in numbering.Roots)
        {
            walk.Push((root, false));
            while (walk.TryPop(out var step))
            {
                var tested = tests.TryGetValue(step.Block, out var slot);
                if (step.Leaving)
                {
                    if (tested) active[slot]--;
                    continue;
                }
                if (tested) active[slot] = active.GetValueOrDefault(slot) + 1;
                var instructions = graph.Blocks[step.Block].Instructions;
                for (var index = 1; index < instructions.Length; index++)
                {
                    if (checks.Contains(instructions[index].Offset) &&
                        _slots.Read(instructions[index - 1]) is { Kind: SlotAccessKind.Load, Slot: var divisor } &&
                        active.GetValueOrDefault(divisor) > 0)
                    {
                        proven.Add(instructions[index].Offset);
                    }
                }
                walk.Push((step.Block, true));
                if (numbering.Children.TryGetValue(step.Block, out var next))
                {
                    foreach (var child in next) walk.Push((child, false));
                }
            }
        }
        return proven.ToImmutable();
    }
}
