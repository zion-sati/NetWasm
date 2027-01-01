// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// The types edits have added to the lists that the last compile answered as a whole: those GetUninitializedObject can make, and,
/// with their numbers, those built from others, as an instantiation is, and those declared.
/// </summary>
internal sealed record UnitAddedLists(ImmutableArray<CliTypeIdentity> Uninitialized, ImmutableArray<MetadataTypeDescriptorLayout> Constructed,
    ImmutableArray<MetadataTypeDescriptorLayout> Described)
{
    // Those of delegates.
    public ImmutableArray<CliTypeIdentity> Delegates { get; init; } = [];

    public static UnitAddedLists None { get; } = new([], [], []);
}
