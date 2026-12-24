// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

// Builds the zone tree from one sweep over the instructions in offset order with the open zones on a stack. Null
// when the zones do not nest, or a zone starts or ends inside an instruction (which the clause checks reject).
internal sealed class NestedZoneBuilder : IExceptionZoneBuilder
{
    public ExceptionZoneIndex? Build(CilMethodBody body, ImmutableArray<ExceptionZone> zones)
    {
        // Outer first: by start, then the longer zone, then the earlier one for equal ranges, which the later
        // one is then inside.
        var order = Enumerable.Range(0, zones.Length).ToArray();
        Array.Sort(order, (left, right) =>
            zones[left].Start != zones[right].Start ? zones[left].Start.CompareTo(zones[right].Start)
            : zones[left].End != zones[right].End ? zones[right].End.CompareTo(zones[left].End)
            : left.CompareTo(right));
        var instructions = body.Instructions;
        var innermost = new int[instructions.Length];
        var parent = new int[zones.Length];
        var traits = new ZoneTraits[zones.Length];
        var nearest = new int[zones.Length];
        // The open zones, each inside the one under it, so their ends never rise toward the top. Validate put every
        // zone's start and end at an instruction or the method's end, so each opens and closes at an instruction.
        var open = new Stack<int>();
        var next = 0;
        for (var index = 0; index < instructions.Length; index++)
        {
            var offset = instructions[index].Offset;
            while (open.TryPeek(out var top) && zones[top].End == offset) open.Pop();
            while (next < order.Length && zones[order[next]].Start == offset)
            {
                var zone = order[next++];
                var holder = open.TryPeek(out var top) ? top : NestedZoneIndex.None;
                // A zone that starts inside another and ends past it overlaps it without nesting.
                if (holder != NestedZoneIndex.None && zones[zone].End > zones[holder].End) return null;
                parent[zone] = holder;
                var kind = zones[zone].Kind;
                var outer = holder == NestedZoneIndex.None ? ZoneTraits.OnlyTries : traits[holder];
                traits[zone] = (outer & ~ZoneTraits.OnlyTries) |
                    (kind == ExceptionZoneKind.Try ? outer & ZoneTraits.OnlyTries : 0) |
                    kind switch
                    {
                        ExceptionZoneKind.Filter => ZoneTraits.Filter,
                        ExceptionZoneKind.Catch => ZoneTraits.Catch,
                        ExceptionZoneKind.Finally or ExceptionZoneKind.Fault => ZoneTraits.FinallyOrFault,
                        _ => 0,
                    };
                nearest[zone] = kind is ExceptionZoneKind.Filter or ExceptionZoneKind.Finally or
                    ExceptionZoneKind.Fault
                    ? zone
                    : holder == NestedZoneIndex.None ? NestedZoneIndex.None : nearest[holder];
                open.Push(zone);
            }
            innermost[index] = open.TryPeek(out var inner) ? inner : NestedZoneIndex.None;
        }
        return new NestedZoneIndex(instructions, zones, innermost, parent, traits, nearest);
    }
}
