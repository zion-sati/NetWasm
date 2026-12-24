// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Reachability.Draining;

// Moves what the queue holds into the batch, in canonical order; the count moved. The order work arrives in
// decides which generic instances the cycle cutoff keeps (the first discovered, up to its breadth), which method's
// path a discovery records and the order the receiver flow gate files candidates in; taken in canonical order, a
// batch gives the same closure whatever order its work was queued in. The work order (a test's shuffle) comes
// first, so only the sort makes the closure independent of it. Smaller instantiations come first, then the rest by
// name: the generic cycle cutoff's breadth keeps the first grown instances it meets, and discovery level by level
// gives those to the shallow ones real programs reach. By name alone the deep ones come first ("Pair<Pair<" sorts
// before "Pair<int"), take the breadth and multiply. Each item's size is counted once, not at every comparison.
internal sealed class CanonicalBatchTaker(IClosureWorkOrder workOrder) : ICanonicalBatchTaker
{
    private readonly IClosureWorkOrder _workOrder = workOrder ?? throw new ArgumentNullException(nameof(workOrder));

    public int Take<T>(Queue<T> queue, List<T> batch, Func<T, int> size, Comparison<T> byName)
    {
        batch.Clear();
        while (queue.TryDequeue(out var item))
        {
            batch.Add(item);
        }
        _workOrder.Order(batch);
        var sized = new (int Size, T Item)[batch.Count];
        for (var index = 0; index < sized.Length; index++)
        {
            sized[index] = (size(batch[index]), batch[index]);
        }
        Array.Sort(sized, (first, second) =>
            first.Size != second.Size ? first.Size.CompareTo(second.Size) : byName(first.Item, second.Item));
        for (var index = 0; index < sized.Length; index++)
        {
            batch[index] = sized[index].Item;
        }
        return batch.Count;
    }
}
