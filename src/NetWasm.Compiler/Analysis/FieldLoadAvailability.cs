// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

// The field loads available at a point of a method (FieldLoadReuser), as a persistent set of its keys' numbers held
// in both of FieldLoadKeys' orders, so that a store changing a group of keys removes only the ones the set holds. A
// block's state is shared, not copied, and a meet that removes nothing gives back the state it was given.
internal sealed class FieldLoadAvailability
{
    private readonly FieldLoadKeys _keys;
    private readonly PersistentBitSet _first;
    private readonly PersistentBitSet _second;

    private FieldLoadAvailability(FieldLoadKeys keys, PersistentBitSet first, PersistentBitSet second)
    {
        _keys = keys;
        _first = first;
        _second = second;
    }

    // Nothing available.
    internal static FieldLoadAvailability None(FieldLoadKeys keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var empty = PersistentBitSet.Empty(keys.Count);
        return new(keys, empty, empty);
    }

    internal bool Holds(int key) => _first.Contains(key);

    internal FieldLoadAvailability With(int key) =>
        Changed(_first.With(key), _second.With(_keys.SecondPlaceOf(key)));

    // Whether a static of the declaring type is available, which says its initializer has run.
    internal bool HoldsStaticOf(string declaringType)
    {
        foreach (var (start, end) in _keys.StaticsOfType(declaringType))
        {
            if (_first.Any(start, end)) return true;
        }
        return false;
    }

    // Without the slots' fields of the definition, which a store to that field of any object may change.
    internal FieldLoadAvailability WithoutSlotFieldsOf(EntityKey definition) =>
        WithoutFirst(_keys.SlotFieldsOf(definition), null);

    // Without the fields a store may change besides the one it names.
    internal FieldLoadAvailability Without(FieldOverwrite overwrite)
    {
        var spared = overwrite.Spared is { } owner ? _keys.OwnedBy(owner) : null;
        var left = this;
        foreach (var run in _keys.Overwritten(overwrite)) left = left.WithoutFirst(run, spared);
        return left;
    }

    // Without the fields of the slot, which a store to the slot changes.
    internal FieldLoadAvailability WithoutFieldsOf(Slot slot) => WithoutSecond(_keys.FieldsOf(slot));

    // Without the statics of the definition, which a store to any of its instantiations' fields may change.
    internal FieldLoadAvailability WithoutStaticsOf(EntityKey definition) => WithoutSecond(_keys.StaticsOf(definition));

    // What both make available; this state itself where the other holds all it does.
    internal FieldLoadAvailability Meet(FieldLoadAvailability other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Changed(_first.Intersect(other._first), _second.Intersect(other._second));
    }

    private FieldLoadAvailability WithoutFirst((int Start, int End) run, PersistentBitSet? spared)
    {
        if (run.Start == run.End) return this;
        var removed = new List<int>();
        var first = _first.Without(run.Start, run.End, removed, spared);
        var second = _second;
        foreach (var key in removed) second = second.Without(_keys.SecondPlaceOf(key));
        return Changed(first, second);
    }

    private FieldLoadAvailability WithoutSecond((int Start, int End) run)
    {
        if (run.Start == run.End) return this;
        var removed = new List<int>();
        var second = _second.Without(run.Start, run.End, removed);
        var first = _first;
        foreach (var place in removed) first = first.Without(_keys.AtSecondPlace(place));
        return Changed(first, second);
    }

    private FieldLoadAvailability Changed(PersistentBitSet first, PersistentBitSet second) =>
        ReferenceEquals(first, _first) && ReferenceEquals(second, _second) ? this : new(_keys, first, second);
}
