// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// A forward pass over the reachable blocks, as StackSlotProducers walks one block back: each stack slot holds the
// instruction that pushed its value, kept through instructions that work above it. An instruction's pushes are known
// from its operation or its callee's signature and its pops from the depth the validator gives after it; one whose
// pushes are not known leaves values of no known producer, and the values it passed escape. A join keeps a slot's
// producer only where every path into it brings that producer's value; otherwise the values meeting there escape, since
// their uses past the join are not followed. An instruction that drops values (pop, leave, endfinally) takes them as any
// other does, but a throw drops the values under its exception unused: its handler starts without them. The entry block
// and each handler and filter start with values of no known producer, whatever branches there too. A block is visited again only when its entry changes, and each slot
// changes once at most after the first visit (to no producer), so the pass is linear in the body's instructions times
// their stack depth.
internal sealed class StackValueOriginAnalysis : IStackValueOriginAnalysis
{
    private const int Unknown = -1;

    public StackValueOrigins Analyze(ValidatedControlFlowGraph validated)
    {
        ArgumentNullException.ThrowIfNull(validated);
        var graph = validated.Graph;
        var instructions = graph.MethodBody.Instructions;
        var indices = new Dictionary<int, int>(instructions.Length);
        for (var index = 0; index < instructions.Length; index++)
        {
            indices[instructions[index].Offset] = index;
        }
        var state = new State(new int[]?[graph.Blocks.Length], new ImmutableArray<int>[instructions.Length], [], []);
        var pending = new SortedSet<int>();
        foreach (var block in graph.Blocks)
        {
            if (graph.ReachableBlocks.Contains(block.Index) &&
                (block.Index == graph.Entry.Index || graph.HandlerEntries.Contains(block.Index)))
            {
                state.Entries[block.Index] = Enumerable.Repeat(Unknown, validated.EntryStacks[block.Index].Length).ToArray();
                pending.Add(block.Index);
            }
        }
        while (pending.Count > 0)
        {
            var block = graph.GetBlock(pending.Min);
            pending.Remove(block.Index);
            var stack = new List<int>(state.Entries[block.Index]!);
            for (var position = 0; position < block.Instructions.Length; position++)
            {
                var index = indices[block.Instructions[position].Offset];
                state.Producers[index] = [.. stack];
                if (position < block.Instructions.Length - 1)
                {
                    Step(state, stack, index, Pushes(instructions[index]),
                        validated.InstructionEntryStacks[instructions[index + 1].Offset].Length);
                    continue;
                }
                End(validated, state, stack, block, index, pending);
            }
        }
        return new(
            [.. state.Producers.Select(static stack => stack.IsDefault ? [] : stack)],
            state.Consumers.ToDictionary(static pair => pair.Key, static pair => pair.Value.ToImmutableHashSet()),
            state.Escaped);
    }

    private sealed record State(
        int[]?[] Entries,
        ImmutableArray<int>[] Producers,
        Dictionary<int, HashSet<int>> Consumers,
        HashSet<int> Escaped);

    // An instruction that passes on to the next: it takes the values above the depth it leaves, less what it pushes.
    private static void Step(State state, List<int> stack, int index, int? pushes, int after)
    {
        if (pushes is not { } count)
        {
            Lose(state, stack, after);
            return;
        }
        Take(state, stack, stack.Count + count - after, index);
        stack.AddRange(Enumerable.Repeat(index, count));
    }

    // A block's last instruction: what it leaves meets each successor's entry.
    private static void End(ValidatedControlFlowGraph validated, State state, List<int> stack, BasicBlock block, int index,
        SortedSet<int> pending)
    {
        var instruction = block.Instructions[^1];
        var successors = validated.Graph.Successors[block.Index];
        if (successors.IsEmpty)
        {
            // A throw takes its exception alone; a return, endfinally, endfilter or rethrow takes all it ends with.
            Take(state, stack, instruction.Operation == CilOperation.Throw ? 1 : stack.Count, index);
            return;
        }
        // Successors of one instruction start at one depth. A branch pushes nothing, and a leave, whose push count is not
        // among the known ones, ends with an empty stack, so it has nothing to let escape.
        Step(state, stack, index, Pushes(instruction), validated.EntryStacks[successors[0]].Length);
        foreach (var successor in successors)
        {
            Meet(state, successor, stack, pending);
        }
    }

    // A path's stack meets a block's entry, as deep as it (the validator checked): a slot keeps its producer where both
    // agree, and otherwise both values escape.
    private static void Meet(State state, int block, List<int> stack, SortedSet<int> pending)
    {
        if (state.Entries[block] is not { } entry)
        {
            state.Entries[block] = [.. stack];
            pending.Add(block);
            return;
        }
        var changed = false;
        for (var slot = 0; slot < entry.Length; slot++)
        {
            var arriving = stack[slot];
            if (entry[slot] == arriving) continue;
            Escape(state, entry[slot]);
            Escape(state, arriving);
            changed |= entry[slot] != Unknown;
            entry[slot] = Unknown;
        }
        if (changed) pending.Add(block);
    }

    // The instruction takes the top values.
    private static void Take(State state, List<int> stack, int count, int index)
    {
        for (var slot = stack.Count - count; slot < stack.Count; slot++)
        {
            if (stack[slot] != Unknown)
            {
                (state.Consumers.TryGetValue(stack[slot], out var consumers) ? consumers : state.Consumers[stack[slot]] = [])
                    .Add(index);
            }
        }
        stack.RemoveRange(stack.Count - count, count);
    }

    // An instruction whose stack effect is not known: every value it passed escapes, and it leaves values of no known
    // producer.
    private static void Lose(State state, List<int> stack, int depth)
    {
        foreach (var producer in stack)
        {
            Escape(state, producer);
        }
        stack.Clear();
        stack.AddRange(Enumerable.Repeat(Unknown, depth));
    }

    private static void Escape(State state, int producer)
    {
        if (producer != Unknown) state.Escaped.Add(producer);
    }

    // How many values an instruction pushes, where that is certain.
    private static int? Pushes(CilInstruction instruction) =>
        StackSlotProducers.Pushed(instruction) ?? CilStackEffects.Of(instruction)?.Pushes;
}
