// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Analysis.Reachability.Draining;
using NetWasm.Compiler.Analysis.Reachability;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Reachability.Draining.DrainFixtures;

namespace NetWasm.Compiler.Tests.Analysis.Reachability.Draining;

public sealed class CanonicalBatchTakerTests
{
    [Fact]
    public void TakesTheWholeQueueSmallerFirstThenByName()
    {
        var order = new Reverse();
        var queue = new Queue<string>(["bb", "c", "a"]);
        var batch = new List<string> { "stale" };

        var count = new CanonicalBatchTaker(order).Take(queue, batch, static item => item.Length, string.CompareOrdinal);

        Assert.Equal(3, count);
        Assert.Equal(["a", "c", "bb"], batch);
        Assert.Empty(queue);
        Assert.Equal(1, order.Calls);
    }

    [Fact]
    public void RequiresTheWorkOrder() => Assert.Throws<ArgumentNullException>(() => new CanonicalBatchTaker(null!));

    private sealed class Reverse : IClosureWorkOrder
    {
        public int Calls { get; private set; }

        public void Order<T>(List<T> batch)
        {
            Calls++;
            batch.Reverse();
        }
    }
}
