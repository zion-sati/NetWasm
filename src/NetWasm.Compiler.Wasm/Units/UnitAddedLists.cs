// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Units;

/// <summary>
/// The types edits have added to the lists that the last compile answered as a whole: those GetUninitializedObject can make, and
/// those whose static constructor RunClassConstructor can run.
/// </summary>
internal sealed record UnitAddedLists(ImmutableArray<CliTypeIdentity> Uninitialized, ImmutableArray<MetadataTypeDescriptorLayout> Described)
{
    public static UnitAddedLists None { get; } = new([], []);
}
