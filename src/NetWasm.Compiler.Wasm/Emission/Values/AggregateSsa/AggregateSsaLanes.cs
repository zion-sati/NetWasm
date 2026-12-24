// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.Wasm.Emission.Values.AggregateSsa;

// The lane arithmetic the planning steps share.
internal static class AggregateSsaLanes
{
    public static IEnumerable<ManagedAggregateSsaLane> Accessed(ManagedAggregateLaneAccess access) =>
        access.LaneOffsets.IsDefaultOrEmpty
            ? Enumerable.Range(0, access.Size / sizeof(int))
                .Select(index => new ManagedAggregateSsaLane(
                    access.Address.Storage,
                    access.Address.ByteOffset + index * sizeof(int)))
            : access.LaneOffsets.Select(offset => new ManagedAggregateSsaLane(access.Address.Storage, offset));

    public static int Order(ManagedAggregateSsaLane lane) => checked(
        ((int)lane.Storage.Kind * 1_000_000) +
        (lane.Storage.Index * 1_000) +
        lane.ByteOffset);

    public static ManagedAggregateSsaValue Resolve(
        ManagedAggregateSsaValue value,
        IReadOnlyDictionary<ManagedAggregateSsaValue, ManagedAggregateSsaValue> replacements)
    {
        while (replacements.TryGetValue(value, out var replacement))
        {
            value = replacement;
        }
        return value;
    }

    public static ImmutableArray<ManagedAggregateSsaLaneValue> Canonicalize(
        ImmutableArray<ManagedAggregateSsaLaneValue> values,
        IReadOnlyDictionary<ManagedAggregateSsaValue, ManagedAggregateSsaValue> replacements) =>
        [.. values.Select(value => value with { Value = Resolve(value.Value, replacements) })];
}
