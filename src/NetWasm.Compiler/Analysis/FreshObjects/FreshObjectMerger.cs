// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis.FreshObjects;

// Where the states disagree on what a stack place or a field holds, it holds a value not known, which may be the object
// either names: a write through it could then reach that object, so the object goes. So does one only one state knows, as
// the other's slots may hold it. Dropping an object can leave a new disagreement, so they are looked for until there is
// none; each time an object goes. A slot they disagree on may hold the object, which goes only if the slot is read.
internal sealed class FreshObjectMerger(IFreshObjectDropper dropper) : IFreshObjectMerger
{
    // The bound keeps a state's size from growing with the body.
    internal const int MaximumPossibleSlots = 256;

    private readonly IFreshObjectDropper _dropper = dropper ?? throw new ArgumentNullException(nameof(dropper));

    public FreshObjectState Merge(FreshObjectState left, FreshObjectState right)
    {
        ArgumentNullException.ThrowIfNull(left);
        ArgumentNullException.ThrowIfNull(right);
        if (ReferenceEquals(left, right)) return left;
        var merged = left;
        while (Disagreements(merged, right).ToHashSet() is { Count: > 0 } lost)
        {
            foreach (var value in lost)
            {
                merged = _dropper.Drop(merged, value);
                right = _dropper.Drop(right, value);
            }
        }
        var differing = ReferenceEquals(merged.Slots, right.Slots) ? []
            : merged.Slots.Except(right.Slots).Concat(right.Slots.Except(merged.Slots)).ToArray();
        var slots = merged.Slots.RemoveRange(differing.Select(static slot => slot.Key));
        var possible = right.PossibleSlots.Concat(differing.Select(static slot => (Slot: slot.Key, Site: slot.Value)))
            .Aggregate(merged.PossibleSlots, static (known, slot) => known.Add(slot));
        var others = right.Stack.Values.ToArray();
        var stack = merged.Stack.Top(Math.Min(merged.Stack.Depth, right.Stack.Depth),
            (place, value) => Equals(value, others[place]) ? value : null);
        var objects = merged.Objects;
        foreach (var (site, fields) in merged.Objects)
        {
            objects = objects.SetItem(site, Common(fields, right.Objects[site]));
        }
        return ReferenceEquals(stack, left.Stack) && ReferenceEquals(slots, left.Slots) && ReferenceEquals(objects, left.Objects) &&
            ReferenceEquals(possible, left.PossibleSlots)
            ? left
            : Bounded(new(stack, slots, objects) { PossibleSlots = possible });
    }

    // The oldest objects go first.
    private FreshObjectState Bounded(FreshObjectState state)
    {
        while (state.PossibleSlots.Count > MaximumPossibleSlots)
        {
            state = _dropper.Drop(state, new FreshValue.Object(state.PossibleSlots.Min(static slot => slot.Site)));
        }
        return state;
    }

    private static ImmutableDictionary<EntityKey, FreshValue?> Common(
        ImmutableDictionary<EntityKey, FreshValue?> left, ImmutableDictionary<EntityKey, FreshValue?> right)
    {
        var common = left;
        foreach (var field in Differing(left, right)) common = common.SetItem(field, null);
        return common;
    }

    // The fields one state knows a value of that the other does not.
    private static IEnumerable<EntityKey> Differing(
        ImmutableDictionary<EntityKey, FreshValue?> left, ImmutableDictionary<EntityKey, FreshValue?> right) =>
        ReferenceEquals(left, right)
            ? []
            : left.Keys.Union(right.Keys).Where(field =>
                !left.TryGetValue(field, out var known) || !right.TryGetValue(field, out var other) || !Equals(known, other));

    // The objects the states do not agree on, each still in one of them.
    private static IEnumerable<FreshValue> Disagreements(FreshObjectState left, FreshObjectState right)
    {
        var values = left.Objects.Keys.Where(site => !right.Objects.ContainsKey(site))
            .Concat(right.Objects.Keys.Where(site => !left.Objects.ContainsKey(site)))
            .Select(static site => (FreshValue?)new FreshValue.Object(site))
            .Concat(StackDisagreements(left.Stack, right.Stack))
            .Concat(left.Objects.Where(known => right.Objects.ContainsKey(known.Key))
                .SelectMany(known => Differing(known.Value, right.Objects[known.Key])
                    .SelectMany(field => new[] { known.Value.GetValueOrDefault(field), right.Objects[known.Key].GetValueOrDefault(field) })));
        return values.OfType<FreshValue.Object>();
    }

    private static IEnumerable<FreshValue?> StackDisagreements(FreshStack left, FreshStack right)
    {
        var common = Math.Min(left.Depth, right.Depth);
        return left.Values.Zip(right.Values).Where(static pair => !Equals(pair.First, pair.Second))
            .SelectMany(static pair => new[] { pair.First, pair.Second })
            .Concat(left.Values.Skip(common))
            .Concat(right.Values.Skip(common));
    }
}
