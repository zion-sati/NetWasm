// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Core.StaticData;

/// <summary>
/// A program's static data as it is placed: the first free address, and what has an address already. A program that takes the
/// place of a running one starts with that one's placements.
/// </summary>
public sealed class StaticDataSpace(int next)
{
    // Only the allocator moves it, so every address keeps to what the running program placed.
    public int Next { get; internal set; } = next;

    // What the running program placed, whose addresses its code and its objects hold.
    public ImmutableDictionary<StaticDataKey, StaticDataPlacement> Kept { get; init; } =
        ImmutableDictionary<StaticDataKey, StaticDataPlacement>.Empty;

    // The bytes a kind's data gets beyond its size, for a later program to write more in the same place.
    public ImmutableDictionary<StaticDataKind, int> Rooms { get; init; } = ImmutableDictionary<StaticDataKind, int>.Empty;

    // What this program placed, in the order it did.
    public List<KeyValuePair<StaticDataKey, StaticDataPlacement>> Placed { get; } = [];
}
