// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Outlining;
using NetWasm.Compiler.Wasm.Outlining.Regions;
using static NetWasm.Compiler.Wasm.Tests.Outlining.OutliningFixtures;

namespace NetWasm.Compiler.Wasm.Tests.Outlining;

public sealed class OutlineBranchReaderTests
{
    private readonly OutlineBranchReader _reader = new();
    private readonly SortedSet<int> _exits = [];

    [Fact]
    public void ABranchInsideTheRegionLeavesNoWay()
    {
        // The region is the inner block.
        Assert.False(Read(Body(Locals(), Block, Block, Br(0), End, End, Get(0)), 2, new(1, [0], false, false)));
        Assert.Empty(_exits);
    }

    [Theory]
    [InlineData(0x0C)]
    [InlineData(0x0D)]
    public void ABranchToABlockWithNoResultsIsAWayOut(byte branch)
    {
        Assert.False(Read(Body(Locals(), Block, [branch, 0], End, Get(0)), 1, new(1, [0], false, false)));
        Assert.Equal([0], _exits);
    }

    [Fact]
    public void ABranchToALoopIsAWayOutWhateverItsType()
    {
        Assert.False(Read(Body(Locals(), [0x03, 0x7F], Br(0), End), 1, new(1, [0], false, false)));
        Assert.Equal([0], _exits);
    }

    [Fact]
    public void ABranchToTheBodysOwnBlockReturns()
    {
        Assert.True(Read(Body(Locals(), Get(0), Br(0)), 1, new(0, [], false, false)));
        Assert.True(Read(Body(Locals(), Get(0), BrIf(0)), 1, new(0, [], false, false),
            WasmFunctionType.Create(CliValueKind.Void, CliValueKind.I4)));
        Assert.Empty(_exits);
    }

    [Fact]
    public void AWayOutTheFunctionCannotReturnFails()
    {
        var block = new TailRegionBounds(1, [0], false, false);
        Assert.Contains("branches out of itself by 0x0e at instruction 1",
            Failure(Body(Locals(), Block, [0x0E, 0x00, 0x00], End, Get(0)), 1, block), StringComparison.Ordinal);
        Assert.Contains("branches out of itself with values at instruction 1",
            Failure(Body(Locals(), [0x02, 0x7F], Br(0), End), 1, block), StringComparison.Ordinal);
        Assert.Contains("returns the body's results by br_if at instruction 1",
            Failure(Body(Locals(), Get(0), BrIf(0)), 1, new(0, [], false, false)), StringComparison.Ordinal);
    }

    private bool Read(byte[] body, int instruction, TailRegionBounds bounds, WasmFunctionType? type = null) =>
        _reader.Read(OutliningFixtures.Read(body, type), Region(instruction, instruction), bounds, instruction, _exits);

    private string Failure(byte[] body, int instruction, TailRegionBounds bounds) =>
        Assert.Throws<InvalidOperationException>(() => Read(body, instruction, bounds)).Message;
}
