// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;

// Roslyn reuses one local for the enumerators of successive loops and inlining copies the receiver into a local per
// call, so a local may hold an older object, whose fields the field locals no longer hold. An allocation makes its local
// fresh and every other stale, a copy carries freshness, and paths that disagree leave a local stale. The blocks are
// walked until nothing changes; each walk only lowers states, so the walks end, and the last one saw the final states.
internal sealed class ObjectFreshnessProver(
    IBlockFreshnessReader inputs,
    IObjectFreshnessTransfer transfer,
    IObjectFreshnessMerger merger) : IObjectFreshnessProver
{
    private readonly IBlockFreshnessReader _inputs = inputs ?? throw new ArgumentNullException(nameof(inputs));
    private readonly IObjectFreshnessTransfer _transfer = transfer ?? throw new ArgumentNullException(nameof(transfer));
    private readonly IObjectFreshnessMerger _merger = merger ?? throw new ArgumentNullException(nameof(merger));

    public bool Proves(ObjectReplacementMethod method, ImmutableArray<ReplaceableAllocation> allocations, IReadOnlySet<int> locals,
        ImmutableArray<ObjectUse> uses)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(locals);
        var facts = new ObjectFreshnessFacts(
            locals.Order().Select(static (local, slot) => (local, slot)).ToDictionary(static pair => pair.local, static pair => pair.slot),
            allocations.Select(static (allocation, number) => (allocation, number))
                .ToDictionary(static pair => pair.allocation.Index + 1, static pair => (pair.allocation.Local, pair.number)),
            uses.Select(static use => use.Load).ToHashSet());
        var states = new ObjectFreshnessStates();
        states.Blocks.Add(method.Graph.Entry.Index, [.. Enumerable.Repeat(ObjectFreshnessStates.Stale, facts.Slots.Count)]);
        while (true)
        {
            var step = Walk(method, facts, states);
            if (!step.Changed) return !step.LoadsStale;
        }
    }

    private ObjectFreshnessStep Walk(ObjectReplacementMethod method, ObjectFreshnessFacts facts, ObjectFreshnessStates states)
    {
        var changed = false;
        var loadsStale = false;
        foreach (var block in method.Graph.Blocks)
        {
            if (_inputs.Read(method.Body, states, block) is not { } state) continue;
            var step = _transfer.Transfer(method, facts, states, block, state);
            changed |= step.Changed;
            loadsStale |= step.LoadsStale;
            foreach (var successor in method.Graph.Successors[block.Index])
            {
                changed |= _merger.Merge(states.Blocks, successor, state);
            }
        }
        return new(changed, loadsStale);
    }
}
