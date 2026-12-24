// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Outlining.Regions;
using static NetWasm.Compiler.Wasm.Tests.Outlining.OutliningFixtures;

namespace NetWasm.Compiler.Wasm.Tests.Outlining;

public sealed class OutlineOpenerCheckerTests
{
    private readonly OutlineOpenerChecker _checker = new();

    [Theory]
    [InlineData(0x40)]
    [InlineData(0x7F)]
    [InlineData(0x7E)]
    [InlineData(0x7D)]
    [InlineData(0x7C)]
    [InlineData(0x7B)]
    public void AConstructMayHaveNoResultOrOneNumberOrVector(byte type) => Check([0x02, type]);

    [Fact]
    public void AnyOtherBlockTypeFails() => Assert.Contains("opens a construct with block type 0x00 at instruction 1",
        Assert.Throws<InvalidOperationException>(() => Check([0x02, 0x00])).Message, StringComparison.Ordinal);

    // The clauses are catch with a tag past 127, catch_ref, catch_all and catch_all_ref, each to the region's block.
    [Fact]
    public void ATryTableMayCatchInsideTheRegion() =>
        Check([0x1F, 0x40, 0x04, 0x00, 0x80, 0x01, 0x00, 0x01, 0x00, 0x00, 0x02, 0x00, 0x03, 0x00]);

    [Fact]
    public void ATryTableThatCatchesOutsideTheRegionFails() => Assert.Contains(
        "catches at instruction 1 into a construct outside it",
        Assert.Throws<InvalidOperationException>(() => Check([0x1F, 0x40, 0x01, 0x02, 0x01])).Message, StringComparison.Ordinal);

    // The opener inside a block, which is the region.
    private void Check(byte[] opener) => _checker.Check(Read(Body(Locals(), Block, opener, End, End, Get(0))), Region(0, 3),
        new(0, [], false, true), 1);
}
