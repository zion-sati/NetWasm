// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.ExceptionRegions;

// The zones around each instruction, from one sweep over the instructions with the zones open there: a zone opens
// at its start and closes at its end.
internal sealed class ZoneSetBuilder : IExceptionZoneBuilder
{
    public ExceptionZoneIndex Build(CilMethodBody body, ImmutableArray<ExceptionZone> zones)
    {
        var byStart = Enumerable.Range(0, zones.Length).OrderBy(index => zones[index].Start).ToArray();
        var open = new List<int>();
        var next = 0;
        var at = new Dictionary<int, ImmutableArray<ExceptionZone>>(body.Instructions.Length);
        foreach (var instruction in body.Instructions)
        {
            var offset = instruction.Offset;
            open.RemoveAll(index => zones[index].End <= offset);
            while (next < byStart.Length && zones[byStart[next]].Start <= offset)
            {
                if (zones[byStart[next]].End > offset) open.Add(byStart[next]);
                next++;
            }
            at[offset] = open.Count == 0 ? [] : [.. open.Select(index => zones[index])];
        }
        return new ZoneSetIndex(at, zones);
    }
}
