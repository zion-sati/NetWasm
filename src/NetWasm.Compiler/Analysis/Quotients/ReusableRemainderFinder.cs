// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Quotients;

internal sealed class ReusableRemainderFinder : IReusableRemainderFinder
{
    public IReadOnlyCollection<int> Find(ControlFlowGraph graph, QuotientCandidates candidates)
    {
        ArgumentNullException.ThrowIfNull(graph);
        ArgumentNullException.ThrowIfNull(candidates);
        var body = graph.MethodBody;
        var instructions = body.Instructions;
        var indices = Enumerable.Range(0, instructions.Length).ToDictionary(index => instructions[index].Offset);
        var keys = candidates.Divisions.Values.Select(static division => division.Key).ToHashSet();
        // Available quotients at each block's entry: the meet of its predecessors' exits, from all for every block but
        // the entry and the handlers and filters, which start with none: an exception enters them from anywhere in
        // their try, and a handler's own loop may branch back to its first instruction.
        var handlers = body.ExceptionRegions
            .SelectMany(static region => region.FilterOffset is { } filter ? [region.HandlerOffset, filter] : new[] { region.HandlerOffset })
            .ToHashSet();
        var entries = new Dictionary<int, HashSet<QuotientKey>>();
        var exits = new Dictionary<int, HashSet<QuotientKey>>();
        var order = graph.Blocks.Where(block => graph.ReachableBlocks.Contains(block.Index)).Select(static block => block.Index).ToArray();
        foreach (var block in order) exits[block] = [.. keys];
        for (var changed = true; changed;)
        {
            changed = false;
            foreach (var block in order)
            {
                // Every other reachable block has a reachable predecessor.
                var entry = block == graph.Entry.Index || handlers.Contains(graph.GetBlock(block).StartOffset)
                    ? []
                    : graph.Predecessors[block].Where(exits.ContainsKey).Select(predecessor => exits[predecessor])
                        .Aggregate(static (meet, exit) => [.. meet.Intersect(exit)]);
                entries[block] = entry;
                var exit = new HashSet<QuotientKey>(entry);
                foreach (var instruction in graph.GetBlock(block).Instructions)
                {
                    Transfer(exit, indices[instruction.Offset], instructions, candidates.Divisions);
                }
                if (!exit.SetEquals(exits[block]))
                {
                    exits[block] = exit;
                    changed = true;
                }
            }
        }

        var reused = new HashSet<int>();
        foreach (var block in order)
        {
            var available = new HashSet<QuotientKey>(entries[block]);
            foreach (var instruction in graph.GetBlock(block).Instructions)
            {
                var index = indices[instruction.Offset];
                if (candidates.Remainders.TryGetValue(index, out var key) && available.Contains(key)) reused.Add(index);
                Transfer(available, index, instructions, candidates.Divisions);
            }
        }
        return reused;
    }

    // What the instruction leaves available: a store kills the quotients of its slot, then a division adds its own.
    private static void Transfer(HashSet<QuotientKey> available, int index, ImmutableArray<CilInstruction> instructions,
        IReadOnlyDictionary<int, QuotientDivision> divisions)
    {
        var instruction = instructions[index];
        if (instruction.Operation is CilOperation.StoreLocal or CilOperation.StoreArgument)
        {
            var stored = new QuotientOperand(
                instruction.Operation == CilOperation.StoreLocal ? CilOperation.LoadLocal : CilOperation.LoadArgument,
                ((CilOperand.Index)instruction.Operand).Value);
            available.RemoveWhere(key => key.Dividend == stored || key.Divisor == stored);
        }
        if (divisions.TryGetValue(index, out var division)) available.Add(division.Key);
    }
}
