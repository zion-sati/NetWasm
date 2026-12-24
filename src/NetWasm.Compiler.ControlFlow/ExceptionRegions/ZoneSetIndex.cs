// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

// The zones around each offset as sets, for zones that need not nest: a try may overlap another without either
// holding the other, which the validator leaves to structuring to accept or refuse.
internal sealed class ZoneSetIndex(
    Dictionary<int, ImmutableArray<ExceptionZone>> index,
    ImmutableArray<ExceptionZone> zones) : ExceptionZoneIndex
{
    internal override bool InAny(int offset) => At(offset).Length != 0;

    internal override bool InFilter(int offset) => At(offset).Any(static zone => zone.Kind == ExceptionZoneKind.Filter);

    internal override bool InFinallyOrFault(int offset) =>
        At(offset).Any(static zone => zone.Kind is ExceptionZoneKind.Finally or ExceptionZoneKind.Fault);

    internal override bool InCatch(int offset) => At(offset).Any(static zone => zone.Kind == ExceptionZoneKind.Catch);

    internal override bool OnlyInTries(int offset) => At(offset).All(static zone => zone.Kind == ExceptionZoneKind.Try);

    internal override bool Same(int left, int right) => SameZones(At(left), At(right));

    internal override bool LeavesFilterFinallyOrFault(int source, int target)
    {
        var around = At(target);
        return At(source).Any(zone =>
            zone.Kind is ExceptionZoneKind.Filter or ExceptionZoneKind.Finally or ExceptionZoneKind.Fault &&
            !around.Contains(zone));
    }

    internal override bool Enters(int source, int target)
    {
        var around = At(source);
        return At(target).Any(zone => !around.Contains(zone));
    }

    // The zones around an offset: from the index where an instruction starts there, else (an invalid target, which
    // the checks that follow report) by a scan of the zones.
    private ImmutableArray<ExceptionZone> At(int offset) =>
        index.TryGetValue(offset, out var at) ? at : ZonesAt(zones, offset);

    private static ImmutableArray<ExceptionZone> ZonesAt(
        ImmutableArray<ExceptionZone> zones,
        int offset)
    {
        var count = 0;
        foreach (var zone in zones)
        {
            if (offset >= zone.Start && offset < zone.End) count++;
        }
        if (count == 0) return [];
        var builder = ImmutableArray.CreateBuilder<ExceptionZone>(count);
        foreach (var zone in zones)
        {
            if (offset >= zone.Start && offset < zone.End) builder.Add(zone);
        }
        return builder.MoveToImmutable();
    }

    private static bool SameZones(
        ImmutableArray<ExceptionZone> left,
        ImmutableArray<ExceptionZone> right)
    {
        if (left.Length != right.Length)
        {
            return false;
        }
        foreach (var zone in left)
        {
            if (!right.Any(candidate =>
                    candidate.Kind == zone.Kind &&
                    candidate.Start == zone.Start &&
                    candidate.End == zone.End &&
                    candidate.Identity == zone.Identity &&
                    candidate.Part == zone.Part))
            {
                return false;
            }
        }
        return true;
    }
}
