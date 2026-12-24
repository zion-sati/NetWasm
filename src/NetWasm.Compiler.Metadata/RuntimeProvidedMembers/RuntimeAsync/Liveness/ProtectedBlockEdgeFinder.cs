// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Metadata.RuntimeProvidedMembers.RuntimeAsync.Liveness;

// Every instruction in a protected block may go on to its handler or filter: the blocks holding each instruction,
// found in one sweep over the instructions with the blocks open there (nested, so a stack).
internal sealed class ProtectedBlockEdgeFinder : IFlowEdgeFinder
{
    public IReadOnlyList<(int Source, int Target)> Find(CilMethodBody body, IReadOnlyDictionary<int, int> positions)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(positions);
        var instructions = body.Instructions;
        var blocks = body.ExceptionRegions
            .GroupBy(region => (Start: region.TryOffset, End: region.TryOffset + region.TryLength))
            .Select(group => (group.Key.Start, group.Key.End, Entries: group
                .SelectMany(region => region.FilterOffset is { } filter
                    ? new[] { region.HandlerOffset, filter }
                    : new[] { region.HandlerOffset })
                .Where(positions.ContainsKey)
                .Select(offset => positions[offset])
                .ToArray()))
            .OrderBy(block => block.Start)
            .ThenByDescending(block => block.End)
            .ToArray();
        var edges = new List<(int Source, int Target)>();
        var open = new List<int>();
        var next = 0;
        for (var position = 0; position < instructions.Length; position++)
        {
            var offset = instructions[position].Offset;
            open.RemoveAll(index => blocks[index].End <= offset);
            while (next < blocks.Length && blocks[next].Start <= offset)
            {
                if (blocks[next].End > offset) open.Add(next);
                next++;
            }
            foreach (var index in open)
            {
                foreach (var entry in blocks[index].Entries) edges.Add((position, entry));
            }
        }
        return edges;
    }
}
