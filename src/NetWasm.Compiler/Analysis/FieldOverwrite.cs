// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis;

// The slot a field is reached through and the type whose field is taken off it.
internal readonly record struct FieldOwner(Slot Slot, EntityKey Type);

// The fields a store may change besides the one it names: those living in From or a later kind of place whose value may
// hold what the store writes. A store through a slot's pointer spares the other fields of the type reached through that
// slot, which don't overlap the stored one.
internal readonly record struct FieldOverwrite(FieldContainer From, FieldStorage Stored)
{
    public FieldOwner? Spared { get; init; }

    public bool MayChange(FieldContainer container, FieldStorage held, FieldOwner? owner) =>
        container >= From && MayHold(held) && (Spared is not { } spared || owner != spared);

    // Whether a value of that storage may hold what the store writes.
    public bool MayHold(FieldStorage held) => Stored == held || Stored == FieldStorage.Either || held == FieldStorage.Either;
}
