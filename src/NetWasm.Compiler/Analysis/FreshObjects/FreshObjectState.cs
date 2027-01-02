// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.FreshObjects;

// What a point of a method knows. Objects are the newest ones their newobj made that only this state reaches: every
// reference to one is on the stack, in a slot listed here or in a field of another, so nothing else can write its fields,
// and one that anything else may reach is not listed. A field not listed still holds its type's default, and a null value
// is one not known. PossibleSlots are those that hold an object on some of the paths here and something else on others: a
// local inlining gave a call in a loop still holds what the last iteration left in it, which nothing reads.
internal sealed record FreshObjectState(
    FreshStack Stack,
    ImmutableDictionary<Slot, int> Slots,
    ImmutableDictionary<int, ImmutableDictionary<EntityKey, FreshValue?>> Objects)
{
    public ImmutableHashSet<(Slot Slot, int Site)> PossibleSlots { get; init; } = [];

    public static FreshObjectState Empty { get; } = new(FreshStack.Empty, ImmutableDictionary<Slot, int>.Empty,
        ImmutableDictionary<int, ImmutableDictionary<EntityKey, FreshValue?>>.Empty);
}
