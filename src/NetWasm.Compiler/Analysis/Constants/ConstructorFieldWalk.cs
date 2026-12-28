// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.Constants;

internal interface IConstructorFieldWalk
{
    // Reads the constructor forward from its entry, the step reading each instruction it knows: of the fields, those
    // set on every path to a normal return before anything else can see what the step guards (an instance
    // constructor's object; a class constructor's statics, before any other code runs) and before they are loaded, and
    // whether the step found it seen on some path the constructor can run. hasObject says that what the step guards is
    // there from the entry on, with no field set; without it the step makes it, and until then no field can be found unset.
    ConstructorFieldFlowResult Walk(ManagedMethodBody method, IReadOnlyCollection<EntityKey> fields, IConstructorInstructionStep step,
        bool hasObject = true);
}

internal interface IConstructorInstructionStep
{
    // Reads one instruction into the block's state, given the method a call, callvirt or newobj resolves to (null for
    // any other instruction and for a call that resolves to none); whether it read it. The walk reads the rest.
    bool Read(CilInstruction instruction, MethodInstanceModel? callee, ConstructorBlockState state);
}

// The fields a constructor stores before anything else can see its object, and whether its object may be seen.
internal readonly record struct ConstructorFieldFlowResult(ImmutableHashSet<EntityKey> Stored, bool Escaped);

// The walk both constructor kinds and a method that creates objects share. The blocks are read forward from the entry with the fields set so far, met
// over edges as the fields set on every edge; a handler or filter starts with none, so code that runs after an
// exception relies on no store. The step reads what each kind reads its own way; the walk reads the rest alike: dup,
// the branches, leave, ret (where every field not set yet fails), throw (only a throw of what may be the object shows
// it), any other instruction by its stack effect (popping what may be the object shows it), and an instruction whose
// effect is not known, which may run code or hand on the object: it shows it, and leaves the height the next entry
// has, or at the block's end the height its successors start with (IL gives them all one). A field loaded before it is
// set fails too: the result is the fields that never failed, read once more from the final block entries.
//
// Cost: blocks are read again only when their entry changes, and an entry only loses fields and turns slots and locals
// to may-be-the-object, so each block is read at most once more than it has fields, slots and locals, each read linear
// in its instructions.
internal sealed class ConstructorFieldWalk(
    IStackEffectResolver effects,
    ICalledMethodResolver calls,
    IUnsetFieldFailer unsetFields,
    IConstructorEscapeRecorder escapes) : IConstructorFieldWalk
{
    private readonly IStackEffectResolver _effects = effects ?? throw new ArgumentNullException(nameof(effects));
    private readonly ICalledMethodResolver _calls = calls ?? throw new ArgumentNullException(nameof(calls));
    private readonly IUnsetFieldFailer _unsetFields = unsetFields ?? throw new ArgumentNullException(nameof(unsetFields));
    private readonly IConstructorEscapeRecorder _escapes = escapes ?? throw new ArgumentNullException(nameof(escapes));

    public ConstructorFieldFlowResult Walk(ManagedMethodBody method, IReadOnlyCollection<EntityKey> fields, IConstructorInstructionStep step,
        bool hasObject = true)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(step);
        var escaped = false;
        var graph = method.ControlFlow.Graph;
        var stacks = method.ControlFlow.InstructionEntryStacks;
        var indexes = new Dictionary<EntityKey, int>(fields.Count);
        foreach (var field in fields) indexes.TryAdd(field, indexes.Count);
        var count = indexes.Count;
        var entries = new State?[graph.Blocks.Length];
        var locals = graph.MethodBody.Locals.Length;
        // The locals some store gave the object, which a handler may read whatever edge it came from.
        var spilled = new bool[locals];
        // A handler's or filter's first block starts with no field set, whatever the edges into it say.
        var pinned = new HashSet<int>();
        foreach (var region in graph.MethodBody.ExceptionRegions)
        {
            foreach (var offset in region.FilterOffset is { } filter ? [region.HandlerOffset, filter] : new[] { region.HandlerOffset })
            {
                if (!stacks.TryGetValue(offset, out var stack)) continue;
                var block = graph.GetBlockAtOffset(offset).Index;
                pinned.Add(block);
                entries[block] = new(new bool[count], [.. Enumerable.Repeat(ConstructorValue.Other, stack.Length)], new ConstructorValue[locals]);
            }
        }
        var work = new Queue<int>();
        var queued = new bool[graph.Blocks.Length];
        foreach (var block in pinned) Enqueue(block);
        if (!pinned.Contains(graph.Entry.Index))
        {
            entries[graph.Entry.Index] = new([.. Enumerable.Repeat(!hasObject, count)], [], new ConstructorValue[locals]);
            Enqueue(graph.Entry.Index);
        }
        while (work.TryDequeue(out var block))
        {
            queued[block] = false;
            var exit = Read(block, failures: null);
            if (exit is null) continue;
            foreach (var successor in graph.Successors[block])
            {
                if (pinned.Contains(successor)) continue;
                if (entries[successor] is not { } entered)
                {
                    entries[successor] = new((bool[])exit.Stored.Clone(), [.. exit.Stack], [.. exit.Locals]);
                    Enqueue(successor);
                }
                else if (Meet(entered, exit))
                {
                    Enqueue(successor);
                }
            }
        }
        // The failures, read from the entries the blocks settled on.
        var failed = new bool[count];
        for (var block = 0; block < graph.Blocks.Length; block++)
        {
            if (entries[block] is not null) Read(block, failed);
        }
        return new([.. indexes.Where(pair => !failed[pair.Value]).Select(static pair => pair.Key)], escaped);

        // A local first given the object: every handler may now find the object in it.
        void Spill(int local)
        {
            if (spilled[local]) return;
            spilled[local] = true;
            foreach (var block in pinned)
            {
                entries[block]!.Locals[local] = ConstructorValue.MaybeThis;
                Enqueue(block);
            }
        }

        void Enqueue(int block)
        {
            if (queued[block]) return;
            queued[block] = true;
            work.Enqueue(block);
        }

        // Reads the block from its entry; with failures, marks the fields that fail. Null where the block leaves its
        // successors nothing (it ends in a ret).
        State? Read(int index, bool[]? failures)
        {
            var entered = entries[index]!;
            var state = new ConstructorBlockState(method.Method, indexes, (bool[])entered.Stored.Clone(), [.. entered.Stack],
                (ConstructorValue[])entered.Locals.Clone(), failures);
            var stack = state.Stack;
            var instructions = graph.Blocks[index].Instructions;
            for (var position = 0; position < instructions.Length; position++)
            {
                var instruction = instructions[position];
                var callee = instruction.Operation is CilOperation.Call or CilOperation.CallVirtual or CilOperation.NewObject
                    ? _calls.Resolve(instruction)
                    : null;
                if (step.Read(instruction, callee, state)) continue;
                switch (instruction.Operation)
                {
                    case CilOperation.Duplicate:
                        stack.Add(stack[^1]);
                        continue;
                    case CilOperation.Return:
                        _unsetFields.Fail(state);
                        Leave(state);
                        return null;
                    // A branch runs no code and hands nothing on: it only pops what it tests.
                    case CilOperation.Branch:
                        continue;
                    case CilOperation.BranchIfTrue or CilOperation.BranchIfFalse:
                        stack.RemoveAt(stack.Count - 1);
                        continue;
                    case >= CilOperation.BranchIfEqual and <= CilOperation.BranchIfLessThanOrEqualUnsigned:
                        stack.RemoveRange(stack.Count - 2, 2);
                        continue;
                    case CilOperation.Leave:
                        stack.Clear();
                        continue;
                    // A constructor that throws abandons its object; only a throw of the object itself shows it.
                    case CilOperation.Throw:
                        if (stack[^1] != ConstructorValue.Other) _escapes.Record(state);
                        stack.RemoveAt(stack.Count - 1);
                        continue;
                }
                if (_effects.Resolve(instruction) is { } effect && effect.Pops <= stack.Count)
                {
                    if (stack.Skip(stack.Count - effect.Pops).Any(static held => held != ConstructorValue.Other)) _escapes.Record(state);
                    stack.RemoveRange(stack.Count - effect.Pops, effect.Pops);
                    for (var push = 0; push < effect.Pushes; push++) stack.Add(ConstructorValue.Other);
                }
                else
                {
                    _escapes.Record(state);
                    IEnumerable<int> heights = position + 1 < instructions.Length
                        ? [stacks[instructions[position + 1].Offset].Length]
                        : graph.Successors[index].Select(successor => stacks[graph.Blocks[successor].StartOffset].Length);
                    stack.Clear();
                    stack.AddRange(Enumerable.Repeat(ConstructorValue.Other, heights.FirstOrDefault()));
                }
            }
            Leave(state);
            return new(state.Stored, [.. stack], state.Locals);
        }

        // Takes what the block's reading found: whether the object was seen, and the locals given it.
        void Leave(ConstructorBlockState state)
        {
            escaped |= state.Escaped;
            foreach (var local in state.SpilledLocals) Spill(local);
        }
    }

    // Meets the exit into the entry; whether the entry changed.
    private static bool Meet(State entry, State exit)
    {
        var changed = false;
        for (var field = 0; field < entry.Stored.Length; field++)
        {
            if (entry.Stored[field] && !exit.Stored[field])
            {
                entry.Stored[field] = false;
                changed = true;
            }
        }
        changed |= Meet(entry.Stack, exit.Stack);
        changed |= Meet(entry.Locals, exit.Locals);
        return changed;
    }

    // A slot holding different things on two edges may hold the object.
    private static bool Meet(ConstructorValue[] entry, ConstructorValue[] exit)
    {
        var changed = false;
        for (var slot = 0; slot < entry.Length && slot < exit.Length; slot++)
        {
            if (entry[slot] == exit[slot] || entry[slot] == ConstructorValue.MaybeThis) continue;
            entry[slot] = ConstructorValue.MaybeThis;
            changed = true;
        }
        return changed;
    }

    // The fields set on every path so far, and what each stack value and local holds.
    private sealed record State(bool[] Stored, ConstructorValue[] Stack, ConstructorValue[] Locals);
}
