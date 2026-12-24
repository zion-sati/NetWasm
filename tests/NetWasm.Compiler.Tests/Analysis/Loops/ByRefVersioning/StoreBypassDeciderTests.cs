// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.Analysis.Loops.ByRefVersioning;

namespace NetWasm.Compiler.Tests.Analysis.Loops.ByRefVersioning;

public sealed class StoreBypassDeciderTests
{
    // A read can see a copy whose store a branch from at or before it jumps over.
    [Theory]
    [InlineData(new int[0], false)]
    [InlineData(new[] { 6, 1 }, true)]
    [InlineData(new[] { 6, 5 }, false)]
    [InlineData(new[] { 4, 1 }, false)]
    [InlineData(new[] { 9, 1 }, false)]
    public void SeesWhetherABranchBypassesAStore(int[] branches, bool bypassed) =>
        Assert.Equal(bypassed, new StoreBypassDecider().Decide(Sorted(branches), store: 4, read: 7));

    private static (int Target, int Source)[] Sorted(int[] pairs) =>
        [.. pairs.Chunk(2).Select(static pair => (Target: pair[0], Source: pair[1])).OrderBy(static branch => branch.Target)];
}
