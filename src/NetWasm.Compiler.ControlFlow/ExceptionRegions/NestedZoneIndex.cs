// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

// The zones as the tree they form when every two either nest or are apart, as ECMA-335 II.19 has a method's
// protected regions, filters and handlers nest: the zones around an offset are then a chain, the one innermost and
// the zones holding it, so the zones around two offsets are the same when their innermost zones are, and a zone is
// around an offset when its range holds it. Each check is then a lookup instead of a comparison of the zone lists.
internal sealed class NestedZoneIndex(
    ImmutableArray<CilInstruction> instructions,
    ImmutableArray<ExceptionZone> zones,
    int[] innermost,
    int[] parent,
    ZoneTraits[] traits,
    int[] nearestFilterFinallyOrFault) : ExceptionZoneIndex
{
    internal const int None = -1;

    internal override bool InAny(int offset) => At(offset) != None;

    internal override bool InFilter(int offset) => Has(At(offset), ZoneTraits.Filter);

    internal override bool InFinallyOrFault(int offset) => Has(At(offset), ZoneTraits.FinallyOrFault);

    internal override bool InCatch(int offset) => Has(At(offset), ZoneTraits.Catch);

    internal override bool OnlyInTries(int offset) => Has(At(offset), ZoneTraits.OnlyTries);

    internal override bool Same(int left, int right) => At(left) == At(right);

    // The zones around the source that are not around the target are its innermost zone and those holding it, up to
    // the first that holds the target; one of them is a filter, finally or fault when the nearest such zone is.
    internal override bool LeavesFilterFinallyOrFault(int source, int target) =>
        At(source) is var zone && zone != None && nearestFilterFinallyOrFault[zone] is var nearest &&
        nearest != None && !Holds(nearest, target);

    // Every zone around the target holds its innermost one, so they are all around the source when that one is.
    internal override bool Enters(int source, int target) => At(target) is var zone && zone != None && !Holds(zone, source);

    private bool Has(int zone, ZoneTraits trait) => zone != None && (traits[zone] & trait) != 0;

    private bool Holds(int zone, int offset) => offset >= zones[zone].Start && offset < zones[zone].End;

    // The innermost zone around an offset: the one recorded where an instruction starts there, else (a target
    // inside an instruction, or outside the method) the innermost zone around the instruction it lies in that also
    // holds it, since no zone starts inside an instruction.
    private int At(int offset)
    {
        var index = CilInstructionSearch.FirstAtOrAfter(instructions.AsSpan(), offset);
        if (index < instructions.Length && instructions[index].Offset == offset) return innermost[index];
        if (index == 0) return None;
        var zone = innermost[index - 1];
        while (zone != None && !Holds(zone, offset)) zone = parent[zone];
        return zone;
    }
}
