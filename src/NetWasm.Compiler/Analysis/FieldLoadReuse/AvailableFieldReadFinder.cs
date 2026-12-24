// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FieldLoadReuse;

internal sealed class AvailableFieldReadFinder(
    IFieldLoadAvailabilityTransfer transfer,
    IReversePostorderPlacer order) : IAvailableFieldReadFinder
{
    private readonly IFieldLoadAvailabilityTransfer _transfer = transfer ?? throw new ArgumentNullException(nameof(transfer));
    private readonly IReversePostorderPlacer _order = order ?? throw new ArgumentNullException(nameof(order));

    public HashSet<int> Find(
        ControlFlowGraph graph,
        ExceptionalFlow flow,
        ImmutableArray<CilInstruction> instructions,
        IFieldLoadEffects effects,
        FieldLoadAvailability nothing,
        IReadOnlyDictionary<int, int> made,
        IReadOnlyCollection<int> reads)
    {
        var indices = Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset);
        FieldLoadAvailability Through(FieldLoadAvailability available, int index) =>
            _transfer.Transfer(available, nothing, effects.Of(index), made.TryGetValue(index, out var key) ? key : null);
        var entries = Entries(graph, flow, nothing, (block, entry) =>
            graph.GetBlock(block).Instructions.Aggregate(entry, (available, instruction) => Through(available, indices[instruction.Offset])));

        var wanted = reads.ToHashSet();
        var reused = new HashSet<int>();
        foreach (var block in graph.Blocks.Where(block => graph.ReachableBlocks.Contains(block.Index)))
        {
            var available = entries[block.Index]!;
            foreach (var instruction in block.Instructions)
            {
                var index = indices[instruction.Offset];
                if (wanted.Contains(index) && available.Holds(made[index])) reused.Add(index);
                available = Through(available, index);
            }
        }
        return reused;
    }

    // The loads available at each reachable block's entry: nothing at the method's entry, at each handler's and
    // filter's, and over a leave out of a finally; elsewhere what every predecessor's exit holds. A block's entry is
    // first what the first predecessor to reach it leaves and only shrinks after, as every exit does, so a block runs
    // again only when its entry changed, earliest in reverse postorder first, and no state is ever all the keys.
    private FieldLoadAvailability?[] Entries(ControlFlowGraph graph, ExceptionalFlow flow,
        FieldLoadAvailability nothing, Func<int, FieldLoadAvailability, FieldLoadAvailability> exit)
    {
        var roots = new List<int> { graph.Entry.Index };
        roots.AddRange(flow.Entries.Where(graph.ReachableBlocks.Contains).Order());
        var places = _order.Place(graph, roots);
        var entries = new FieldLoadAvailability?[graph.Blocks.Length];
        var queued = new bool[graph.Blocks.Length];
        var work = new PriorityQueue<int, int>();
        foreach (var root in roots)
        {
            entries[root] = nothing;
            queued[root] = true;
            work.Enqueue(root, places[root]);
        }
        while (work.TryDequeue(out var block, out _))
        {
            queued[block] = false;
            var left = exit(block, entries[block]!);
            foreach (var successor in graph.Successors[block])
            {
                var arriving = flow.FinallyLeaves.Contains((block, successor)) ? nothing : left;
                var entry = entries[successor];
                var met = entry?.Meet(arriving) ?? arriving;
                if (ReferenceEquals(met, entry)) continue;
                entries[successor] = met;
                if (queued[successor]) continue;
                queued[successor] = true;
                work.Enqueue(successor, places[successor]);
            }
        }
        return entries;
    }
}
