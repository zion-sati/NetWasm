// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Fusion.Paths;

// A forward pass from the join: which stack slots and locals may hold the value or one made of it, until nothing new does.
// Each visit of a block adds a slot or a local to its entry, so there are at most as many as there are of those.
internal sealed class JoinedValueUseFinder(IStackEffectResolver effects, IValueCarrierClassifier carriers) : IJoinedValueUseFinder
{
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly IValueCarrierClassifier _carriers = carriers ?? throw new ArgumentNullException(nameof(carriers));

    private sealed record Holders(ImmutableHashSet<int> Slots, ImmutableHashSet<int> Locals);

    public int FindLast(ValidatedControlFlowGraph validated, int join, int limit)
    {
        ArgumentNullException.ThrowIfNull(validated);
        var graph = validated.Graph;
        var instructions = graph.MethodBody.Instructions;
        var entries = new Dictionary<int, Holders>();
        var pending = new SortedSet<int>();
        var last = join;
        var first = graph.GetBlockAtOffset(instructions[join].Offset).Index;
        Enter(first, new([validated.EntryStacks[first].Length - 1], []));
        while (pending.Count > 0)
        {
            var block = pending.Min;
            pending.Remove(block);
            Walk(block, entries[block]);
        }
        return last;

        void Enter(int block, Holders holders)
        {
            var start = CilInstructionIndex.Of(instructions, graph.GetBlock(block).Instructions[0]);
            if (start < join || start >= limit) return;
            var known = entries.GetValueOrDefault(block, new([], []));
            var merged = new Holders(known.Slots.Union(holders.Slots), known.Locals.Union(holders.Locals));
            if (merged.Slots.Count == known.Slots.Count && merged.Locals.Count == known.Locals.Count) return;
            entries[block] = merged;
            pending.Add(block);
        }

        void Walk(int block, Holders entry)
        {
            var slots = entry.Slots;
            var locals = entry.Locals;
            var held = locals;
            foreach (var instruction in graph.GetBlock(block).Instructions)
            {
                var depth = validated.InstructionEntryStacks[instruction.Offset].Length;
                var (pops, pushes) = _effects.Resolve(instruction) ?? CilStackEffects.OfControlTransfer(instruction) ?? (depth, 0);
                var local = instruction.Operand is CilOperand.Index { Value: var index } ? index : -1;
                var takes = slots.Any(slot => slot >= depth - pops);
                var loads = instruction.Operation is CilOperation.LoadLocal or CilOperation.LoadLocalAddress && locals.Contains(local);
                if (takes || loads) last = Math.Max(last, CilInstructionIndex.Of(instructions, instruction));
                if (instruction.Operation == CilOperation.StoreLocal)
                {
                    locals = takes ? locals.Add(local) : locals.Remove(local);
                    held = held.Union(locals);
                }
                slots = slots.Where(slot => slot < depth - pops).ToImmutableHashSet();
                if (loads || takes && _carriers.Carries(instruction)) slots = slots.Union(Enumerable.Range(depth - pops, pushes));
            }
            foreach (var next in graph.Successors[block]) Enter(next, new(slots, locals));
            foreach (var next in graph.ExceptionalSuccessors[block]) Enter(next, new([], held));
        }
    }
}
