// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.LeaveChains;

internal sealed class AddedLeavePlacer : IAddedLeavePlacer
{
    public LeavePlacement Place(ImmutableArray<CilInstruction> instructions, ChainPlan plan)
    {
        var ranges = plan.Scopes.Ranges;
        var depths = plan.Scopes.Depths;
        var addedAt = plan.Hops.Added
            .Select((key, number) => (Key: key, Number: number))
            .GroupBy(entry => ranges[entry.Key.Scope].End)
            .ToDictionary(
                group => group.Key,
                group => group.OrderByDescending(entry => depths[entry.Key.Scope]).ThenBy(entry => entry.Number)
                    .Select(entry => entry.Key).ToArray());
        var methodEnd = instructions[^1].NextOffset;
        var starts = new Dictionary<int, int>(instructions.Length + 1);
        var addedIndices = new Dictionary<ChainStep, int>(plan.Hops.Added.Count);
        // For each offset where leaves were added, the index of its first added leave.
        var addedBases = new Dictionary<int, int>(addedAt.Count);
        var position = 0;
        void Place(int offset)
        {
            if (!addedAt.TryGetValue(offset, out var keys)) return;
            addedBases.Add(offset, position);
            foreach (var key in keys) addedIndices.Add(key, position++);
        }
        foreach (var instruction in instructions)
        {
            Place(instruction.Offset);
            starts.Add(instruction.Offset, position++);
        }
        Place(methodEnd);
        starts.Add(methodEnd, position);
        return new LeavePlacement(addedAt, starts, addedIndices, addedBases, position);
    }
}
