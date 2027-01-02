// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

// Where a field store writes. Named: into an object, a static, an array's element or a slot of the method, so in a field
// of that place's own type. Otherwise through a pointer that may see any memory as another type; Through is the slot that
// held the pointer, and the type whose field was taken off it, where the method shows them.
internal readonly record struct FieldStorePlace(bool IsNamed, FieldOwner? Through)
{
    internal static readonly FieldStorePlace Named = new(true, null);
    internal static readonly FieldStorePlace Unknown = new(false, null);
}

internal interface IFieldStorePlaceFinder
{
    // Each instance field store's place, by the store's instruction index.
    IReadOnlyDictionary<int, FieldStorePlace> Find(CilMethodBody body);
}

// A class's field is in an object. A value type's store takes an address, which is followed from where a block pushes it,
// through the ldflda of enclosing structs' fields and a dup, to the store. A place counts only for the fields of the type
// of its value, as its address may be seen as another type's, and a slot's pointer as the slot's only while nothing
// stores to the slot before the field store takes it.
internal sealed class FieldStorePlaceFinder(
    IFieldDeclaringTypeReader declaringTypes,
    IAddressedTypeReader addressedTypes,
    INonFallthroughEntryFinder entries,
    IStackValueConsumerFinder consumers) : IFieldStorePlaceFinder
{
    private readonly IFieldDeclaringTypeReader _declaringTypes = declaringTypes ?? throw new ArgumentNullException(nameof(declaringTypes));
    private readonly IAddressedTypeReader _addressedTypes = addressedTypes ?? throw new ArgumentNullException(nameof(addressedTypes));
    private readonly INonFallthroughEntryFinder _entries = entries ?? throw new ArgumentNullException(nameof(entries));
    private readonly IStackValueConsumerFinder _consumers = consumers ?? throw new ArgumentNullException(nameof(consumers));

    public IReadOnlyDictionary<int, FieldStorePlace> Find(CilMethodBody body)
    {
        ArgumentNullException.ThrowIfNull(body);
        var instructions = body.Instructions;
        var places = new Dictionary<int, FieldStorePlace>();
        for (var index = 0; index < instructions.Length; index++)
        {
            if (instructions[index].Operation == CilOperation.StoreField)
            {
                places[index] = _declaringTypes.Read(instructions[index].Operand) is { IsValueType: false }
                    ? FieldStorePlace.Named
                    : FieldStorePlace.Unknown;
            }
        }
        if (places.Values.Any(static place => !place.IsNamed)) Follow(body, places);
        return places;
    }

    private void Follow(CilMethodBody body, Dictionary<int, FieldStorePlace> places)
    {
        var instructions = body.Instructions;
        var entries = _entries.Find(body);
        // The addresses that reach an ldflda or a store, by that instruction's index, and each slot's last store so far.
        var taken = new Dictionary<int, Address>();
        var stored = new Dictionary<Slot, int>();
        for (var index = 0; index < instructions.Length; index++)
        {
            var instruction = instructions[index];
            if (SlotOf(instruction, CilOperation.StoreLocal, CilOperation.StoreArgument) is { } written) stored[written] = index;
            Address? taking = taken.TryGetValue(index, out var address) && HasField(address, instruction.Operand) ? address : null;
            if (instruction.Operation == CilOperation.StoreField && !places[index].IsNamed && taking is { } target)
            {
                places[index] = Place(target, instruction.Operand, stored);
            }
            if (Pushed(body, index, taking) is { } pushed && Taker(instructions, entries, index) is { } taker)
            {
                taken[taker] = pushed;
            }
        }
    }

    // An address on the stack: one in a place the method names, or one a slot held when LoadedAt read it. First is the
    // field an ldflda took off that slot's pointer, if one did, and Type is the type of the value at the address, null
    // when not known.
    private readonly record struct Address(Slot? Slot, int LoadedAt, CilOperand? First, CliTypeIdentity? Type);

    private Address? Pushed(CilMethodBody body, int index, Address? taking)
    {
        var instruction = body.Instructions[index];
        switch (instruction.Operation)
        {
            case CilOperation.LoadLocal or CilOperation.LoadArgument:
                return new(SlotOf(instruction, CilOperation.LoadLocal, CilOperation.LoadArgument), index, null, null);
            case CilOperation.LoadLocalAddress or CilOperation.LoadArgumentAddress or CilOperation.LoadStaticFieldAddress or
                CilOperation.LoadArrayElementAddress or CilOperation.LoadRectangularArrayElementAddress:
            case CilOperation.LoadFieldAddress when _declaringTypes.Read(instruction.Operand) is { IsValueType: false }:
                return new(null, index, null, _addressedTypes.Read(body, instruction));
            case CilOperation.LoadFieldAddress when taking is { } outer:
                return outer with { First = outer.First ?? instruction.Operand, Type = _addressedTypes.Read(body, instruction) };
            default:
                return null;
        }
    }

    // Whether the field is one of the value at the address: a slot's pointer is taken as one to the field's own type.
    private bool HasField(Address address, CilOperand field) =>
        address is { Slot: not null, First: null } ||
        address.Type is { } type && type == (field is CilOperand.FieldInstance { Value.DeclaringType: var declaring }
            ? declaring
            : _declaringTypes.Read(field) is { } definition ? CliTypeIdentity.FromDefinition(definition) : null);

    private FieldStorePlace Place(Address address, CilOperand field, Dictionary<Slot, int> stored)
    {
        if (address.Slot is not { } slot) return FieldStorePlace.Named;
        return stored.TryGetValue(slot, out var last) && last > address.LoadedAt ||
            _declaringTypes.Read(address.First ?? field) is not { } type
                ? FieldStorePlace.Unknown
                : new(false, new FieldOwner(slot, type.Key));
    }

    // The ldflda or field store the address goes to, directly or as the first copy of a dup.
    private int? Taker(ImmutableArray<CilInstruction> instructions, IReadOnlySet<int> entries, int index)
    {
        var taker = _consumers.Find(instructions, entries, index);
        if (taker is { } copied && instructions[copied].Operation == CilOperation.Duplicate)
        {
            taker = _consumers.Find(instructions, entries, copied, above: 1);
        }
        return taker is { } found && instructions[found].Operation is CilOperation.LoadFieldAddress or CilOperation.StoreField
            ? taker
            : null;
    }

    private static Slot? SlotOf(CilInstruction instruction, CilOperation local, CilOperation argument) =>
        instruction.Operation == local || instruction.Operation == argument
            ? new Slot(instruction.Operation == argument, ((CilOperand.Index)instruction.Operand).Value)
            : null;
}
