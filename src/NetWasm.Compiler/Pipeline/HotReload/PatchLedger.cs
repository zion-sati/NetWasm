// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Pipeline.HotReload;

/// <summary>
/// What the edits since a hot-reload build's last full compile added to it, and the static data left for more: the next
/// free address and the end of the room (PatchReserve), and what a string object's header holds. An edit reads what
/// earlier ones added, since the running program keeps it.
/// </summary>
internal sealed record PatchLedger(int NextAddress, int EndAddress, int StringTypeId)
{
    public ImmutableArray<AppendedString> Strings { get; init; } = [];
}

/// <summary>A literal an edit added, as UTF-16 code units: one may be half of a surrogate pair, which JSON does not hold.</summary>
internal sealed record AppendedString(ImmutableArray<ushort> CodeUnits, int Address);
