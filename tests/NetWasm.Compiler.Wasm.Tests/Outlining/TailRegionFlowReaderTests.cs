// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Outlining;
using NetWasm.Compiler.Wasm.Outlining.Regions;
using static NetWasm.Compiler.Wasm.Tests.Outlining.OutliningFixtures;

namespace NetWasm.Compiler.Wasm.Tests.Outlining;

public sealed class TailRegionFlowReaderTests
{
    private const byte I32 = 0x7F;
    private readonly Recorder _recorder = new();

    [Fact]
    public void ALocalReadBeforeItIsWrittenIsAnInput()
    {
        var flow = Read(Body(Locals(I32, I32), Get(0), Set(1), Get(1), Tee(2), Get(1), Return), 0, 5);

        Assert.Equal([0], flow.Inputs);
        Assert.Equal([0, 1, 2], flow.Used);
        Assert.Equal([1, 2], flow.Written.Order());
        Assert.Equal(2, flow.ReadsInside[1]);
        Assert.Equal(1, flow.ReadsInside[0]);
        Assert.Empty(flow.Exits);
        Assert.True(flow.Returns);
        Assert.False(flow.TailCalls);
    }

    [Fact]
    public void AWriteInsideAConstructCountsOnlyUntilItsElseOrEnd()
    {
        var flow = Read(Body(Locals(I32, I32), Get(0), If, Get(0), Set(1), Get(0), Set(1), [0x05], Get(1), Set(2), End, Get(2), Return),
            0, 11);

        Assert.Equal([0, 1, 2], flow.Inputs);
        Assert.Equal([1], _recorder.Openers);
    }

    [Fact]
    public void TheWalksStateIsClearedForTheNextRegion()
    {
        var body = OutliningFixtures.Read(Body(Locals(I32), Get(0), Set(1), Return));
        var state = new OutlineBodyState(body, [1, 0], new bool[2]);

        Reader().Read(state, Region(0, 2), new(0, [], false, false));

        Assert.Equal([false, false], state.Written);
    }

    [Fact]
    public void DroppedCallsAreNoPartOfTheWalk()
    {
        var flow = Read(Body(Locals(), Call, [0x00]), 0, 1, drop: 1);

        Assert.False(flow.Returns);
        Assert.Empty(flow.Used);
    }

    [Theory]
    [InlineData(new byte[] { 0x0C, 0x00 })]
    [InlineData(new byte[] { 0x0D, 0x00 })]
    [InlineData(new byte[] { 0x0E, 0x00, 0x00 })]
    [InlineData(new byte[] { 0xD5, 0x00 })]
    [InlineData(new byte[] { 0xD6, 0x00 })]
    public void ABranchesWaysOutAreItsReaders(byte[] branch)
    {
        _recorder.Returns = true;

        var flow = Read(Body(Locals(), Block, branch, End, Get(0)), 1, 1, new(1, [0], false, false));

        Assert.True(flow.Returns);
        Assert.Equal([7], flow.Exits);
        Assert.Equal([1], _recorder.Branches);
    }

    [Theory]
    [InlineData(new byte[] { 0x12, 0x01 })]
    [InlineData(new byte[] { 0x13, 0x00, 0x00 })]
    public void ATailCallReturns(byte[] call)
    {
        var flow = Read(Body(Locals(), call), 0, 0);

        Assert.True(flow.Returns);
        Assert.True(flow.TailCalls);
    }

    [Fact]
    public void ARegionThatClosesAConstructItDidNotOpenFails() => Assert.Contains(
        "closes at instruction 2 a construct it did not open", Failure(Body(Locals(), Block, Get(0), End, Get(0), Return),
            1, 4, new(1, [0], false, false)), StringComparison.Ordinal);

    [Theory]
    [InlineData(new byte[] { 0x06, 0x40, 0x0B }, 0)]
    [InlineData(new byte[] { 0x06, 0x40, 0x07, 0x00, 0x0B }, 1)]
    [InlineData(new byte[] { 0x06, 0x40, 0x19, 0x0B }, 1)]
    [InlineData(new byte[] { 0x06, 0x40, 0x18, 0x00 }, 1)]
    [InlineData(new byte[] { 0x06, 0x40, 0x19, 0x09, 0x00, 0x0B }, 2)]
    public void LegacyExceptionHandlingFails(byte[] code, int instruction) => Assert.Contains(
        $"holds legacy exception handling at instruction {instruction}",
        Failure(Body(Locals(), code), instruction, instruction, new(0, [], false, false)), StringComparison.Ordinal);

    [Fact]
    public void RejectsAMissingCollaborator()
    {
        Assert.Throws<ArgumentNullException>(() => new TailRegionFlowReader(null!, _recorder));
        Assert.Throws<ArgumentNullException>(() => new TailRegionFlowReader(_recorder, null!));
    }

    private TailRegionFlowReader Reader() => new(_recorder, _recorder);

    private TailRegionFlow Read(byte[] code, int start, int end, TailRegionBounds? bounds = null, int drop = 0)
    {
        var body = OutliningFixtures.Read(code);
        return Reader().Read(new(body, new int[body.Locals.Length], new bool[body.Locals.Length]), Region(start, end, drop),
            bounds ?? new(0, [], false, false));
    }

    private string Failure(byte[] code, int start, int end, TailRegionBounds bounds) =>
        Assert.Throws<InvalidOperationException>(() => Read(code, start, end, bounds)).Message;

    private sealed class Recorder : IOutlineOpenerChecker, IOutlineBranchReader
    {
        public List<int> Openers { get; } = [];

        public List<int> Branches { get; } = [];

        public bool Returns { get; set; }

        public void Check(WasmBody body, WasmOutlineRegion region, TailRegionBounds bounds, int instruction) =>
            Openers.Add(instruction);

        public bool Read(WasmBody body, WasmOutlineRegion region, TailRegionBounds bounds, int instruction, ISet<int> exits)
        {
            Branches.Add(instruction);
            exits.Add(7);
            return Returns;
        }
    }
}
