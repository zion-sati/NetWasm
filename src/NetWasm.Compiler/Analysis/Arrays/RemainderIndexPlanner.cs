// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Arrays.GuardedIndexes;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Arrays;

// `array[(uint)x % (uint)array.Length]`, as a hash table reads its bucket: an unsigned remainder is below its divisor. Reading
// the length of a null array throws, and so does dividing by a length of zero, so an access that runs after them has an array
// and an index within it. The length and the access read the array from one slot. The access took its array before its index,
// so a slot that still holds it there held it where the length was read, too.
internal sealed class RemainderIndexPlanner(IHeldSlotsReader slots, IHeldSlotResolver held) : IArrayBoundsCheckEliminationPlanner
{
    private readonly IHeldSlotsReader _slots = slots ?? throw new ArgumentNullException(nameof(slots));
    private readonly IHeldSlotResolver _held = held ?? throw new ArgumentNullException(nameof(held));

    public ImmutableHashSet<int> Plan(ValidatedControlFlowGraph controlFlow)
    {
        ArgumentNullException.ThrowIfNull(controlFlow);
        var instructions = controlFlow.Graph.MethodBody.Instructions;
        if (!instructions.Any(static instruction => instruction.Operation == CilOperation.RemainderUnsigned)) return [];
        var slots = _slots.Read(controlFlow);
        return [.. Enumerable.Range(0, instructions.Length)
            .Where(place => Consumed(instructions[place].Operation) is > 0 and var consumed &&
                Divisor(slots, slots.Producer(place, consumed - 2)) is { } array &&
                _held.Resolve(slots, slots.Producer(place, consumed - 1), place) is { } accessed && accessed == array)
            .Select(place => instructions[place].Offset)];
    }

    // The slot of the array whose length the producer divided by.
    private Slot? Divisor(HeldSlots slots, int? producer) =>
        producer is { } remainder && slots.Instructions[remainder].Operation == CilOperation.RemainderUnsigned &&
        slots.Producer(remainder, 0) is { } conversion && slots.Instructions[conversion].Operation == CilOperation.ConvertInt32 &&
        slots.Producer(conversion, 0) is { } length && slots.Instructions[length].Operation == CilOperation.LoadArrayLength
            ? _held.Resolve(slots, slots.Producer(length, 0), length)
            : null;

    private static int Consumed(CilOperation operation) => operation switch
    {
        CilOperation.LoadArrayElement or CilOperation.LoadArrayElementReference or CilOperation.LoadArrayElementAddress => 2,
        CilOperation.StoreArrayElement or CilOperation.StoreArrayElementReference => 3,
        _ => 0,
    };
}
