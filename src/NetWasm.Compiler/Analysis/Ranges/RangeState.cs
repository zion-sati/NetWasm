// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Ranges;

// The ranges a method's slots and evaluation stack hold at one point.
internal sealed record RangeState(RangeSlots Slots, ImmutableList<RangeValue> Stack)
{
    public SlotSums Sums { get; init; } = SlotSums.None;

    public bool Holds(RangeState other) => Slots.SameAs(other.Slots) && Stack.SequenceEqual(other.Stack) && Sums == other.Sums;
}
