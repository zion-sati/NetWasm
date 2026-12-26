// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

using static ObjectReplacementFixtures;

public sealed class LocalOriginFinderTests
{
    // 0: local 1's object, by allocation 0; 5: local 2 = local 1; 9: local 3's object, by allocation 1.
    private static readonly Dictionary<int, ObjectStores> Stores = new()
    {
        [7] = new([0, 5, 9], [new(1, 0, 0), new(2, null, 1), new(3, 1, 0)]),
        [8] = new([4], [new(2, null, 1)]),
    };

    private readonly LocalOriginFinder _finder = new();

    [Theory]
    [InlineData(1, 1, 0)]
    [InlineData(4, 2, null)]
    [InlineData(6, 2, 0)]
    [InlineData(9, 1, 0)]
    [InlineData(10, 3, 1)]
    [InlineData(10, 1, null)]
    [InlineData(int.MaxValue, 2, null)]
    public void TheLastAllocationDecides(int before, int local, int? allocation) =>
        Assert.Equal(allocation is { } made ? new LocalOrigin(made, default) : null, _finder.Find(Stores, 7, before, local));

    [Theory]
    [InlineData(7, 0, 1, 1)]
    [InlineData(8, 4, 2, 2)]
    [InlineData(8, 5, 2, 1)]
    [InlineData(8, 5, 3, 3)]
    [InlineData(6, 5, 2, 2)]
    public void WithNoneTheBlocksStartDoes(int block, int before, int local, int start) =>
        Assert.Equal(new LocalOrigin(null, new(block, start)), _finder.Find(Stores, block, before, local));

    [Fact]
    public void MissingInputsAreRefused() => Assert.Throws<ArgumentNullException>(() => _finder.Find(null!, 0, 0, 0));
}
