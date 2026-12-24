// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Analysis.Loops.InvariantSlots;

internal sealed class LoopSlotSelector : ILoopSlotSelector
{
    public LoopSlots Select(ShapedLoop loop, IReadOnlyList<CheckedSlotAccess> accesses, IReadOnlyDictionary<Slot, List<int>> stores,
        Arrays.LoopElementRanges? range, IReadOnlySet<Slot> excluded)
    {
        var (head, back) = (loop.Head, loop.Back);
        var slots = new HashSet<Slot>();
        var addressed = new HashSet<Slot>();
        for (var at = First(accesses, head); at < accesses.Count && accesses[at].Index <= back; at++)
        {
            var access = accesses[at];
            if (StoredIn(stores, access.Slot, head, back)) continue;
            slots.Add(access.Slot);
            if (access.Address) addressed.Add(access.Slot);
        }
        // A range test reads its arrays' lengths, so each is tested for null ahead of it; an array no test can spare
        // (excluded) leaves the loop's ranges untested.
        if (range is not null && range.Arrays.Any(array => excluded.Contains(new Slot(array.IsArgument, array.Index)))) range = null;
        if (range is not null) slots.UnionWith(range.Arrays.Select(static array => new Slot(array.IsArgument, array.Index)));
        return new([.. slots.OrderBy(static slot => slot.IsArgument).ThenBy(static slot => slot.Index)], addressed, range);
    }

    private static bool StoredIn(IReadOnlyDictionary<Slot, List<int>> stores, Slot slot, int head, int back)
    {
        if (!stores.TryGetValue(slot, out var at)) return false;
        var found = at.BinarySearch(head);
        if (found < 0) found = ~found;
        return found < at.Count && at[found] <= back;
    }

    private static int First(IReadOnlyList<CheckedSlotAccess> accesses, int index)
    {
        var (low, high) = (0, accesses.Count);
        while (low < high)
        {
            var middle = (low + high) / 2;
            if (accesses[middle].Index < index) low = middle + 1;
            else high = middle;
        }
        return low;
    }
}
