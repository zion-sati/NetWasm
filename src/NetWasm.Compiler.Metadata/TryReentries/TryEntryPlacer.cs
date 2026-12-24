// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.TryReentries;

internal sealed class TryEntryPlacer : ITryEntryPlacer
{
    public TryEntryPlacement Place(
        ImmutableArray<CilInstruction> instructions,
        TryEntryPlan plan,
        IReadOnlyDictionary<int, TryReentry> reentries)
    {
        var starts = new Dictionary<int, int>(instructions.Length + 1);
        var entries = new Dictionary<ExceptionZone, int>();
        var length = 0;
        foreach (var instruction in instructions)
        {
            foreach (var zone in plan.TriesAt.GetValueOrDefault(instruction.Offset, []))
            {
                entries[zone] = length;
                // The entry point's nop, and a dispatch's three instructions to test and three to take each target and
                // the branch of every other entry.
                length += 1 + (plan.Targets.TryGetValue(zone, out var targets) ? targets.Length * 6 + 1 : 0);
            }
            starts[instruction.Offset] = length;
            length += reentries.ContainsKey(instruction.Offset) ? 3 : 1;
        }
        starts[instructions[^1].NextOffset] = length;
        return new(starts, entries, length);
    }
}
