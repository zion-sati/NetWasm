// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

// A slot's field, or a static field when Owner is null, where the field lives (Object for a static) and what its value
// holds.
internal readonly record struct FieldLoadKey(Slot? Owner, string Field, EntityKey Definition, string DeclaringType,
    EntityKey DeclaringDefinition, FieldContainer Container, FieldStorage Storage);

// The keys a method's field load reuse tracks, numbered so that each group an instruction changes at once is a run of
// numbers, or one for each kind of storage: in one order the statics of a declaring type, whose first access may run its
// initializer, and the slots' fields of a definition, which a store to that field of any object changes, by what the
// fields hold and then by where they live, so that the fields a store may overwrite are, of each storage it may write,
// the ones from a kind of place on; in the other the statics of a definition, which a store to any instantiation's field
// changes, and the fields of a slot, which a store to the slot changes. A key's number is its place in the first order.
internal sealed class FieldLoadKeys
{
    private readonly Dictionary<FieldLoadKey, int> _numbers = [];
    private readonly Dictionary<string, List<(int Start, int End)>> _staticsOfType = new(StringComparer.Ordinal);
    private readonly Dictionary<EntityKey, (int Start, int End)> _slotFieldsOfDefinition = [];
    // Where each storage's fields living in each kind of place begin in the first order, and where the storage's end.
    private readonly Dictionary<(FieldStorage Storage, FieldContainer Container), int> _starts = [];
    private readonly Dictionary<FieldStorage, int> _ends = [];
    private readonly Dictionary<FieldOwner, PersistentBitSet> _ownedBy = [];
    private readonly Dictionary<EntityKey, (int Start, int End)> _staticsOfDefinition = [];
    private readonly Dictionary<Slot, (int Start, int End)> _fieldsOfSlot = [];
    private readonly EntityKey[] _declaring;
    private readonly int[] _secondPlaces;
    private readonly int[] _secondOrder;

    // Numbers the keys, which are distinct.
    internal FieldLoadKeys(IEnumerable<FieldLoadKey> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var staticsByType = new Dictionary<(string Type, FieldStorage Storage), List<FieldLoadKey>>();
        var slotFieldsByDefinition = new Dictionary<EntityKey, List<FieldLoadKey>>();
        foreach (var key in keys)
        {
            if (key.Owner is null) Group(staticsByType, (key.DeclaringType, key.Storage)).Add(key);
            else Group(slotFieldsByDefinition, key.Definition).Add(key);
        }
        var order = new List<FieldLoadKey>();
        // A definition's keys stay one run, as a store to its field changes them all, so they go with the latest kind
        // among them: a field read through a slot holding a value goes with the same field read through a pointer,
        // which an overwrite may change, at the cost of being read again where it need not be. Instantiations that
        // hold different storages (a T of int and of string) go with the storage that may be either.
        var places = slotFieldsByDefinition.ToLookup(static group => (
            Storage: group.Value.Select(static key => key.Storage).Distinct().Count() == 1 ? group.Value[0].Storage : FieldStorage.Either,
            Container: group.Value.Max(static key => key.Container)));
        foreach (var storage in Enum.GetValues<FieldStorage>())
        {
            foreach (var container in Enum.GetValues<FieldContainer>())
            {
                _starts[(storage, container)] = order.Count;
                if (container == FieldContainer.Object) NumberStatics(staticsByType, storage, order);
                Number(places[(storage, container)], _slotFieldsOfDefinition, order);
            }
            _ends[storage] = order.Count;
        }
        for (var number = 0; number < order.Count; number++) _numbers.Add(order[number], number);
        _declaring = [.. order.Select(static key => key.DeclaringDefinition)];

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

    // First order: the statics of a declaring type, a run for each storage they have; the slots' fields of a definition,
    // empty when none.
    internal IReadOnlyList<(int Start, int End)> StaticsOfType(string declaringType) =>
        _staticsOfType.TryGetValue(declaringType, out var runs) ? runs : [];

    internal (int Start, int End) SlotFieldsOf(EntityKey definition) => _slotFieldsOfDefinition.GetValueOrDefault(definition);

    // The fields the overwrite may change, those it spares included: a run for each storage.
    internal IEnumerable<(int Start, int End)> Overwritten(FieldOverwrite overwrite) => _ends
        .Where(storage => overwrite.MayHold(storage.Key))
        .Select(storage => (_starts[(storage.Key, overwrite.From)], storage.Value));

    // The fields of the owner's type read through its slot, by number.
    internal PersistentBitSet OwnedBy(FieldOwner owner)
    {
        if (_ownedBy.TryGetValue(owner, out var owned)) return owned;
        owned = PersistentBitSet.Empty(Count);
        var (start, end) = FieldsOf(owner.Slot);
        for (var place = start; place < end; place++)
        {
            var number = _secondOrder[place];
            if (_declaring[number] == owner.Type) owned = owned.With(number);
        }
        _ownedBy.Add(owner, owned);
        return owned;
    }

    // Second order: the statics of a definition; the fields of a slot. Empty when none.
    internal (int Start, int End) StaticsOf(EntityKey definition) => _staticsOfDefinition.GetValueOrDefault(definition);

    internal (int Start, int End) FieldsOf(Slot slot) => _fieldsOfSlot.GetValueOrDefault(slot);

    private static List<FieldLoadKey> Group<TGroup>(Dictionary<TGroup, List<FieldLoadKey>> groups, TGroup group)
        where TGroup : notnull
    {
        if (!groups.TryGetValue(group, out var members)) groups.Add(group, members = []);
        return members;
    }

    private void NumberStatics(Dictionary<(string Type, FieldStorage Storage), List<FieldLoadKey>> statics, FieldStorage storage,
        List<FieldLoadKey> order)
    {
        foreach (var (group, members) in statics)
        {
            if (group.Storage != storage) continue;
            if (!_staticsOfType.TryGetValue(group.Type, out var runs)) _staticsOfType.Add(group.Type, runs = []);
            runs.Add((order.Count, order.Count + members.Count));
            order.AddRange(members);
        }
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
