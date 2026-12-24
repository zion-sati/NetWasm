// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Analysis;

// Each local's new index and, for each new index, the first local it holds.
internal sealed record LocalSlots(int[] Index, List<int> First)
{
    public int Count => First.Count;
}

internal interface IBlockLocalSlotAssigner
{
    // A candidate takes the lowest slot of its type that no candidate in any of its blocks holds; every other local
    // keeps a slot of its own.
    LocalSlots Assign(ShareableLocals locals, BlockLocalAppearances appearances);
}

internal sealed class BlockLocalSlotAssigner : IBlockLocalSlotAssigner
{
    public LocalSlots Assign(ShareableLocals locals, BlockLocalAppearances appearances)
    {
        ArgumentNullException.ThrowIfNull(locals);
        ArgumentNullException.ThrowIfNull(appearances);
        var (candidates, blocks) = (appearances.Candidates, appearances.Blocks);
        var index = new int[candidates.Length];
        var first = new List<int>();
        var slotsByType = new Dictionary<(CliValueKind, CliTypeIdentity), List<int>>();
        var held = new HashSet<(int Block, int Slot)>();
        for (var local = 0; local < candidates.Length; local++)
        {
            if (!candidates[local])
            {
                index[local] = first.Count;
                first.Add(local);
                continue;
            }
            var type = locals.Types[local];
            if (!slotsByType.TryGetValue(type, out var slots))
            {
                slots = [];
                slotsByType.Add(type, slots);
            }
            var appearing = blocks[local] ?? [];
            var slot = slots.FirstOrDefault(slot => appearing.All(block => !held.Contains((block, slot))), -1);
            if (slot < 0)
            {
                slot = first.Count;
                first.Add(local);
                slots.Add(slot);
            }
            foreach (var block in appearing)
            {
                held.Add((block, slot));
            }
            index[local] = slot;
        }
        return new(index, first);
    }
}
