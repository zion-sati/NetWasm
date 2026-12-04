// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;

namespace NetWasm.Compiler.Analysis.Reachability;

// The order the closure takes up each batch of its work in: the methods queued since the last batch, the intrinsic
// address bodies, the dispatches. The compiler takes them as queued; a test shuffles them by a seed, to show which
// results depend on the order work arrives in (the closure must not).
internal interface IClosureWorkOrder
{
    void Order<T>(List<T> batch);
}

internal sealed class QueuedClosureWorkOrder : IClosureWorkOrder
{
    public static readonly QueuedClosureWorkOrder Instance = new();

    private QueuedClosureWorkOrder()
    {
    }

    public void Order<T>(List<T> batch) => ArgumentNullException.ThrowIfNull(batch);
}

// Shuffles each batch with a generator seeded once per closure, so a seed gives the same orders on every run.
internal sealed class SeededClosureWorkOrder(int seed) : IClosureWorkOrder
{
    private readonly Random _random = new(seed);

    public void Order<T>(List<T> batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        for (var index = batch.Count - 1; index > 0; index--)
        {
            var other = _random.Next(index + 1);
            (batch[index], batch[other]) = (batch[other], batch[index]);
        }
    }
}
