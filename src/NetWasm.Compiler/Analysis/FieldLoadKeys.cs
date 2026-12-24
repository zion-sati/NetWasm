// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

// A slot's field, or a static field when Owner is null, and the kind of value the field lives in (Object for a static,
// which no store of a whole value overwrites).
internal readonly record struct FieldLoadKey(Slot? Owner, string Field, EntityKey Definition, string DeclaringType,
    FieldContainer Container);

// The keys a method's field load reuse tracks, numbered so that each group an instruction changes at once is a run of
// numbers: in one order the statics of a declaring type, whose first access may run its initializer, and the slots'
// fields of a definition, which a store to that field of any object changes, by the kind of value the field lives in,
// so that the fields a store of a whole value may change through a managed pointer are the ones from a kind on; in the
// other the statics of a definition, which a store to any instantiation's field changes, and the fields of a slot,
// which a store to the slot changes. A key's number is its place in the first order.
internal sealed class FieldLoadKeys
{
    private readonly Dictionary<FieldLoadKey, int> _numbers = [];
    private readonly Dictionary<string, (int Start, int End)> _staticsOfType = new(StringComparer.Ordinal);
    private readonly Dictionary<EntityKey, (int Start, int End)> _slotFieldsOfDefinition = [];
    // Where the slots' fields living in each kind of value begin in the first order; they end with it.
    private readonly int[] _slotFieldsFrom = new int[Enum.GetValues<FieldContainer>().Length];
    private readonly Dictionary<EntityKey, (int Start, int End)> _staticsOfDefinition = [];
    private readonly Dictionary<Slot, (int Start, int End)> _fieldsOfSlot = [];
    private readonly int[] _secondPlaces;
    private readonly int[] _secondOrder;

    // Numbers the keys, which are distinct.
    internal FieldLoadKeys(IEnumerable<FieldLoadKey> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var staticsByType = new Dictionary<string, List<FieldLoadKey>>(StringComparer.Ordinal);
        var slotFieldsByDefinition = new Dictionary<EntityKey, List<FieldLoadKey>>();
        foreach (var key in keys)
        {
            if (key.Owner is null) Group(staticsByType, key.DeclaringType).Add(key);
            else Group(slotFieldsByDefinition, key.Definition).Add(key);
        }
        var order = new List<FieldLoadKey>();
        Number(staticsByType, _staticsOfType, order);
        // A definition's keys stay one run, as a store to its field changes them all, so they go with the latest kind
        // among them: a field read through a slot holding a value goes with the same field read through a pointer,
        // which an overwrite may change, at the cost of being read again where it need not be.
        foreach (var container in Enum.GetValues<FieldContainer>())
        {
            _slotFieldsFrom[(int)container] = order.Count;
            Number(slotFieldsByDefinition.Where(group => group.Value.Max(static key => key.Container) == container),
                _slotFieldsOfDefinition, order);
        }
        for (var number = 0; number < order.Count; number++) _numbers.Add(order[number], number);

        var staticsByDefinition = new Dictionary<EntityKey, List<FieldLoadKey>>();
        var fieldsBySlot = new Dictionary<Slot, List<FieldLoadKey>>();
        foreach (var key in order)
        {
            if (key.Owner is { } owner) Group(fieldsBySlot, owner).Add(key);
            else Group(staticsByDefinition, key.Definition).Add(key);
        }
        var secondOrder = new List<FieldLoadKey>(order.Count);
        Number(staticsByDefinition, _staticsOfDefinition, secondOrder);
        Number(fieldsBySlot, _fieldsOfSlot, secondOrder);
        _secondPlaces = new int[order.Count];
        _secondOrder = new int[order.Count];
        for (var place = 0; place < secondOrder.Count; place++)
        {
            var number = _numbers[secondOrder[place]];
            _secondPlaces[number] = place;
            _secondOrder[place] = number;
        }
    }

    internal int Count => _numbers.Count;

    internal int NumberOf(FieldLoadKey key) => _numbers[key];

    // The key's place in the second order, and the key at a place there.
    internal int SecondPlaceOf(int number) => _secondPlaces[number];

    internal int AtSecondPlace(int place) => _secondOrder[place];

    // First order: the statics of a declaring type; the slots' fields of a definition. Empty when none.
    internal (int Start, int End) StaticsOfType(string declaringType) => _staticsOfType.GetValueOrDefault(declaringType);

    internal (int Start, int End) SlotFieldsOf(EntityKey definition) => _slotFieldsOfDefinition.GetValueOrDefault(definition);

    // The slots' fields living in that kind of value or a later one.
    internal (int Start, int End) SlotFieldsFrom(FieldContainer container) => (_slotFieldsFrom[(int)container], Count);

    // Second order: the statics of a definition; the fields of a slot. Empty when none.
    internal (int Start, int End) StaticsOf(EntityKey definition) => _staticsOfDefinition.GetValueOrDefault(definition);

    internal (int Start, int End) FieldsOf(Slot slot) => _fieldsOfSlot.GetValueOrDefault(slot);

    private static List<FieldLoadKey> Group<TGroup>(Dictionary<TGroup, List<FieldLoadKey>> groups, TGroup group)
        where TGroup : notnull
    {
        if (!groups.TryGetValue(group, out var members)) groups.Add(group, members = []);
        return members;
    }

    private static void Number<TGroup>(IEnumerable<KeyValuePair<TGroup, List<FieldLoadKey>>> groups,
        Dictionary<TGroup, (int Start, int End)> runs, List<FieldLoadKey> order)
        where TGroup : notnull
    {
        foreach (var (group, members) in groups)
        {
            runs.Add(group, (order.Count, order.Count + members.Count));
            order.AddRange(members);
        }
    }
}
