// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Ranges;

// The slots known to hold a sum of another slot, so what a branch says of the one it says of the other. Most points of a
// method know none.
internal sealed record SlotSums
{
    private readonly ImmutableDictionary<int, SlotSum> _sums;

    private SlotSums(ImmutableDictionary<int, SlotSum> sums) => _sums = sums;

    public static SlotSums None { get; } = new(ImmutableDictionary<int, SlotSum>.Empty);

    public SlotSum? this[int slot] => _sums.TryGetValue(slot, out var sum) ? sum : null;

    // After a store to the slot: it holds this sum, or one not known, and no other slot holds a sum of it any more.
    public SlotSums Stored(int slot, SlotSum? sum)
    {
        var kept = _sums.IsEmpty ? _sums
            : _sums.RemoveRange(_sums.Where(known => known.Key == slot || known.Value.Slot == slot).Select(static known => known.Key));
        return With(sum is { } held && held.Slot != slot ? kept.SetItem(slot, held) : kept);
    }

    // What both paths to a point know.
    public SlotSums Common(SlotSums other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return ReferenceEquals(this, other) ? this
            : With(_sums.RemoveRange(_sums.Where(known => other[known.Key] != known.Value).Select(static known => known.Key)));
    }

    public bool Equals(SlotSums? other) => ReferenceEquals(this, other) ||
        other is not null && _sums.Count == other._sums.Count && _sums.All(known => other[known.Key] == known.Value);

    public override int GetHashCode() => _sums.Count;

    private SlotSums With(ImmutableDictionary<int, SlotSum> sums) => ReferenceEquals(sums, _sums) ? this : sums.IsEmpty ? None : new(sums);
}
