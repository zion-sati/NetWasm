// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Outlining.Regions;
using static NetWasm.Compiler.Wasm.Tests.Outlining.OutliningFixtures;

namespace NetWasm.Compiler.Wasm.Tests.Outlining;

public sealed class TailRegionBoundsReaderTests
{
    private readonly TailRegionBoundsReader _reader = new();

    [Fact]
    public void ReadsTheConstructsAroundARegionThatLeavesByItsLastInstruction()
    {
        var bounds = _reader.Read(Read(Body(Locals(), Block, [0x03, 0x40], Get(0), Return, End, End, Get(0))), Region(2, 3));

        Assert.Equal(2, bounds.Depth);
        Assert.Equal([0, 1], bounds.Around);
        Assert.False(bounds.UnderTry);
        Assert.False(bounds.FallsThrough);
    }

    [Theory]
    [InlineData(new byte[] { 0x1F, 0x40, 0x00 })]
    [InlineData(new byte[] { 0x06, 0x40 })]
    public void ARegionInsideATryIsUnderIt(byte[] opener)
    {
        var bounds = _reader.Read(Read(Body(Locals(), opener, Return, End, Get(0))), Region(1, 1));

        Assert.True(bounds.UnderTry);
    }

    [Fact]
    public void ARegionMayFallIntoItsBlocksEndItsElseOrTheBodysEnd()
    {
        byte[] drop = [0x1A];
        var body = Read(Body(Locals(), Get(0), If, Get(0), drop, [0x05], Get(0), drop, End, Get(0)));

        Assert.True(_reader.Read(body, Region(2, 3)).FallsThrough);
        Assert.True(_reader.Read(body, Region(5, 6)).FallsThrough);
        Assert.True(_reader.Read(body, Region(8, 8)).FallsThrough);
    }

    [Fact]
    public void ARegionThatEndsOutsideTheBodyOrBeforeItsDropsFails()
    {
        var body = Read(Body(Locals(), Call, Get(0)));

        Assert.Contains("ends at instruction 2", Failure(body, Region(0, 2)), StringComparison.Ordinal);
        Assert.Contains("ends at instruction 0", Failure(body, Region(0, 0, drop: 1)), StringComparison.Ordinal);
    }

    [Fact]
    public void ARegionThatEndsAtAnotherDepthFails() => Assert.Contains("ends at depth 1, not its start's 0",
        Failure(Read(Body(Locals(), Block, Get(0), Return, End, Get(0))), Region(0, 2)), StringComparison.Ordinal);

    [Fact]
    public void ARegionThatFallsIntoAnotherInstructionFails()
    {
        Assert.Contains("ends in 0x20, which falls through", Failure(
            Read(Body(Locals(), Get(0), Return)), Region(0, 0)), StringComparison.Ordinal);
        // The end after the region is a deeper construct's, which the region holds only a part of.
        Assert.Contains("ends in 0x02, which falls through", Failure(
            Read(Body(Locals(), Block, End, Get(0))), Region(0, 0)), StringComparison.Ordinal);
    }

    private string Failure(NetWasm.Compiler.Wasm.Outlining.WasmBody body, NetWasm.Compiler.Wasm.Outlining.WasmOutlineRegion region) =>
        Assert.Throws<InvalidOperationException>(() => _reader.Read(body, region)).Message;
}
