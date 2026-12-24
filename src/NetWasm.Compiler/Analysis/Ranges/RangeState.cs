// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Analysis.Ranges;

// The ranges a method's slots and evaluation stack hold at one point.
internal sealed record RangeState(IntegerRange?[] Slots, ImmutableList<RangeValue> Stack)
{
    public bool Holds(RangeState other) => Slots.SequenceEqual(other.Slots) && Stack.SequenceEqual(other.Stack);
}
