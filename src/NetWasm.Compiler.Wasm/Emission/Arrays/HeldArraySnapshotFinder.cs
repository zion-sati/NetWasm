// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.CallLifetimes;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

// Follows the method's edges forward: a call leaves every array's snapshot held across it, a store of the array takes a
// new one, and so does the entry of a loop that accesses the array. What a path gives joins with the others by union.
// An edge into an exception handler is not followed, so a loop there may keep a snapshot it could read again.
internal sealed class HeldArraySnapshotFinder(ICallingInstructionClassifier calls) : IHeldArraySnapshotFinder
{
    private readonly ICallingInstructionClassifier _calls = calls ?? throw new ArgumentNullException(nameof(calls));

    public ImmutableArray<ImmutableHashSet<ArrayReferenceSlot>> Find(
        StructuredMethod method, ImmutableHashSet<ArrayReferenceSlot> slots, ImmutableArray<ArrayReadingLoop> loops)
    {
        ArgumentNullException.ThrowIfNull(method);
        ArgumentNullException.ThrowIfNull(slots);
        var effects = method.Blocks.ToDictionary(pair => pair.Key, pair => Read(pair.Value, slots));
        var entered = loops.SelectMany((loop, index) => loop.Blocks.Select(block => (block, index)))
            .ToLookup(pair => pair.block, pair => pair.index);
        var held = loops.Select(_ => ImmutableHashSet<ArrayReferenceSlot>.Empty).ToArray();
        var incoming = method.Blocks.Keys.ToDictionary(block => block, _ => ImmutableHashSet<ArrayReferenceSlot>.Empty);
        var pending = new Queue<StructuredBlockId>(method.Blocks.Keys);
        while (pending.TryDequeue(out var block))
        {
            var outgoing = effects[block].Apply(incoming[block]);
            foreach (var successor in method.Blocks[block].Exit.GetSuccessors())
            {
                var arriving = outgoing;
                foreach (var index in entered[successor].Where(index => !loops[index].Blocks.Contains(block)))
                {
                    held[index] = held[index].Union(outgoing.Intersect(loops[index].Slots));
                    arriving = arriving.Except(loops[index].Slots);
                }
                var joined = incoming[successor].Union(arriving);
                if (joined.Count != incoming[successor].Count)
                {
                    incoming[successor] = joined;
                    pending.Enqueue(successor);
                }
            }
        }
        return [.. held];
    }

    private Effect Read(StructuredBlockDefinition block, ImmutableHashSet<ArrayReferenceSlot> slots)
    {
        var held = ImmutableHashSet<ArrayReferenceSlot>.Empty;
        var stored = ImmutableHashSet<ArrayReferenceSlot>.Empty;
        foreach (var instruction in block.Instructions)
        {
            if (instruction.Operation is CilOperation.StoreLocal or CilOperation.StoreArgument)
            {
                var slot = new ArrayReferenceSlot(
                    instruction.Operation == CilOperation.StoreArgument, CilOperandReader.GetIndex(instruction));
                held = held.Remove(slot);
                stored = stored.Add(slot);
            }
            else if (_calls.Calls(instruction))
            {
                held = slots;
            }
        }
        return new(held, stored);
    }

    // The arrays a block leaves held whatever it is entered with, and those it stores.
    private sealed record Effect(ImmutableHashSet<ArrayReferenceSlot> Held, ImmutableHashSet<ArrayReferenceSlot> Stored)
    {
        public ImmutableHashSet<ArrayReferenceSlot> Apply(ImmutableHashSet<ArrayReferenceSlot> incoming) =>
            incoming.Except(Stored).Union(Held);
    }
}
