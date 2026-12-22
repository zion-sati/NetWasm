// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.Core;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.NullChecks.ByRefs;

internal enum AddressOriginKind
{
    Unknown,
    NonNull,
    // A local or argument the block has not stored or dereferenced.
    Loaded,
    // A local or argument the block stored a value not known non-null to.
    Stored,
}

// The data reference of the array a slot holds, whose elements are of Element's type.
internal readonly record struct ArrayDataReference(Slot Array, CliTypeIdentity Element);

// Where a value on the stack comes from.
// Room: for a non-null address in a static's initial data, the bytes from it to the data's end (0 when unknown).
// Value: the value as a linear value of the slots, where it is followed.
// Source: the slot the block read this value from. Data: for a non-null address, the data reference of the array
// a slot held, of its element type. Neither says the slot still holds it: a store of the slot ends every bound on it
// for the rest of the block, so a value read before the store never meets a bound (AddressOriginReader).
internal readonly record struct AddressOrigin(
    AddressOriginKind Kind,
    Slot Slot,
    Int128 Room = default,
    LinearValue? Value = null,
    Slot? Source = null,
    ArrayDataReference? Data = null)
{
    public static AddressOrigin Unknown => default;
    public static AddressOrigin NonNull => new(AddressOriginKind.NonNull, default);

    public static AddressOrigin Within(Int128 room) => new(AddressOriginKind.NonNull, default, room);
}
