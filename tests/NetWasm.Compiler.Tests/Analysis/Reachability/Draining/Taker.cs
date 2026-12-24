// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Reachability.Draining;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Draining;

// Takes a queue in the order it holds.
internal sealed class Taker : ICanonicalBatchTaker
{
    public int Take<T>(Queue<T> queue, List<T> batch, Func<T, int> size, Comparison<T> byName)
    {
        batch.Clear();
        while (queue.TryDequeue(out var item)) batch.Add(item);
        return batch.Count;
    }
}
