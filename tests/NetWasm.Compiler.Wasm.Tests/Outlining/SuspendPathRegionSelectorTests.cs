// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Outlining;

namespace NetWasm.Compiler.Wasm.Tests.Outlining;

// A suspension path runs from a call of the marker to the first instruction at its depth that does not fall through
// (the suspension exit's return, or, in a body inlined into a caller, the branch to the caller's continuation) or, before
// one, to the last instruction of its block (a leave from a protected block, whose conditional branch the block's end
// follows). Only a path that leaves its function and nowhere else moves; any other keeps only its marker dropped.
public sealed class SuspendPathRegionSelectorTests
{
    // Past 127, so the call's index takes two LEB128 bytes.
    private const uint Marker = 200;
    private const byte I32 = 0x7F;

    private static readonly WasmFunctionType Unary = WasmFunctionType.Create(CliValueKind.I4, CliValueKind.I4);
    private static readonly byte[] Call = [0x10, 0xC8, 0x01];
    private static readonly byte[] End = [0x0B];
    private static readonly byte[] Block = [0x02, 0x40];
    private static readonly byte[] TryTable = [0x1F, 0x40, 0x00];
    private static readonly byte[] Return = [0x0F];

    [Fact]
    public void APathRunsToItsReturnPastTheConstructsItOpens()
    {
        // 0 block, 1 local.get, 2 br_if, 3 marker, 4 block, 5 local.get, 6 br_if, 7 end, 8 i32.const, 9 return, 10 end
        var body = Decode(Block, Get(0), BrIf(0), Call, Block, Get(0), BrIf(0), End, Const(1), Return, End, Const(0));

        Assert.Equal([new WasmOutlineRegion(3, 9, WasmOutlineRegionKind.Tail, 1, true)], Select(body));
    }

    [Fact]
    public void APathInlinedIntoItsEntryBranchesToItsContinuationAndStays()
    {
        // 0 block, 1 marker, 2 i32.const, 3 local.set, 4 br 0, 5 end, 6 local.get
        var body = Decode(Block, Call, Const(1), Set(0), Br(0), End, Get(0));

        Assert.Equal([new WasmOutlineRegion(1, 1, WasmOutlineRegionKind.Kept, 1, false)], Select(body));
    }

    [Fact]
    public void APathThatAlsoBranchesOutBeforeItsReturnStays()
    {
        // Two ways out, the return and the branch to the block around the path: 0 block, 1 marker, 2 local.get,
        // 3 br_if 0, 4 i32.const, 5 return, 6 end, 7 local.get
        var body = Decode(Block, Call, Get(0), BrIf(0), Const(1), Return, End, Get(0));

        Assert.Equal([new WasmOutlineRegion(1, 1, WasmOutlineRegionKind.Kept, 1, false)], Select(body));
    }

    [Fact]
    public void APathReturningByABranchToTheFunctionsBlockMoves()
    {
        // 0 block, 1 marker, 2 i32.const, 3 br 1, 4 end, 5 local.get
        var body = Decode(Block, Call, Const(1), Br(1), End, Get(0));

        Assert.Equal([new WasmOutlineRegion(1, 3, WasmOutlineRegionKind.Tail, 1, true)], Select(body));
    }

    [Fact]
    public void APathEndingInAThrowMoves()
    {
        // 0 block, 1 marker, 2 throw 0, 3 end, 4 local.get
        var body = Decode(Block, Call, [0x08, 0x00], End, Get(0));

        Assert.Equal([new WasmOutlineRegion(1, 2, WasmOutlineRegionKind.Tail, 1, true)], Select(body));
    }

    [Fact]
    public void AStayingPathLeavesTheNextOneToMove()
    {
        // 0 block, 1 marker, 2 br 0, 3 end, 4 marker, 5 i32.const, 6 return
        var body = Decode(Block, Call, Br(0), End, Call, Const(2), Return);

        Assert.Equal(
            [
                new WasmOutlineRegion(1, 1, WasmOutlineRegionKind.Kept, 1, false),
                new WasmOutlineRegion(4, 6, WasmOutlineRegionKind.Tail, 1, true),
            ],
            Select(body));
    }

    [Fact]
    public void EachPathOfABodyIsARegionInBodyOrder()
    {
        // 0 try_table, 1 marker, 2 i32.const, 3 return, 4 end, 5 marker, 6 i32.const, 7 return
        var body = Decode(TryTable, Call, Const(1), Return, End, Call, Const(2), Return);

        Assert.Equal(
            [
                new WasmOutlineRegion(1, 3, WasmOutlineRegionKind.Tail, 1, true),
                new WasmOutlineRegion(5, 7, WasmOutlineRegionKind.Tail, 1, true),
            ],
            Select(body));
    }

    [Fact]
    public void WithoutUnprotectedPathsAPathOutsideEveryTryTableKeepsOnlyItsMarkerDropped()
    {
        // 0 try_table, 1 block, 2 marker, 3 i32.const, 4 return, 5 end, 6 end, 7 marker, 8 i32.const, 9 return
        var body = Decode(TryTable, Block, Call, Const(1), Return, End, End, Call, Const(2), Return);

        Assert.Equal(
            [
                new WasmOutlineRegion(2, 4, WasmOutlineRegionKind.Tail, 1, true),
                new WasmOutlineRegion(7, 7, WasmOutlineRegionKind.Kept, 1, false),
            ],
            new SuspendPathRegionSelector(Marker, Call, movesUnprotectedPaths: false).Select(body));
    }

    [Fact]
    public void APathLeavingItsProtectedBlockFallsIntoTheBlocksEndAndStays()
    {
        // The leave's conditional branch on its target, then the try_table's end: 0 block, 1 try_table, 2 marker,
        // 3 i32.const, 4 local.set, 5 local.get, 6 br_if 1, 7 end, 8 end, 9 local.get
        var body = Decode(Block, TryTable, Call, Const(1), Set(1), Get(1), BrIf(1), End, End, Get(0));

        Assert.Equal([new WasmOutlineRegion(2, 2, WasmOutlineRegionKind.Kept, 1, false)], Select(body));
    }

    [Fact]
    public void APathAtTheBodysTopFallsIntoItsLastEndAndMoves()
    {
        // 0 marker, 1 i32.const, 2 local.set, 3 local.get
        var body = Decode(Call, Const(1), Set(0), Get(0));

        Assert.Equal([new WasmOutlineRegion(0, 3, WasmOutlineRegionKind.Tail, 1, true)], Select(body));
    }

    [Fact]
    public void APathHoldingNothingPastItsMarkerIsADefect()
    {
        var body = Decode(Block, Call, End, Get(0));

        var failure = Assert.Throws<InvalidOperationException>(() => Select(body));
        Assert.Contains("holds nothing past its marker", failure.Message, StringComparison.Ordinal);
    }

    // An inlined callee that always suspends: its path runs on into its caller's.
    [Fact]
    public void APathThatRunsOnIntoAnotherStaysAndTheOtherMoves()
    {
        var body = Decode(Call, Get(0), Set(1), Call, Const(1), Return);

        Assert.Equal(
        [
            new WasmOutlineRegion(0, 0, WasmOutlineRegionKind.Kept, DropLeading: 1, HandlersIgnoreRegionWrites: false),
            new WasmOutlineRegion(3, 5, WasmOutlineRegionKind.Tail, DropLeading: 1, HandlersIgnoreRegionWrites: true),
        ], Select(body));
    }

    [Fact]
    public void APathThatHoldsAnotherInAConstructStays()
    {
        var body = Decode(Call, Block, Call, Const(1), Return, End, Const(1), Return);

        Assert.Equal(
            [(0, WasmOutlineRegionKind.Kept), (2, WasmOutlineRegionKind.Tail)],
            Select(body).Select(static region => (region.Start, region.Kind)));
    }

    [Fact]
    public void ABodyThatDoesNotCallTheMarkerHoldsNoPathAndIsNotDecoded()
    {
        // A call of another function whose index shares the marker's first LEB128 byte, then bytes that don't decode.
        var body = Decode(Get(0), [0x10, 0xC8, 0x02], [0xFF, 0xFF]);

        Assert.Empty(Select(body));
    }

    private static System.Collections.Immutable.ImmutableArray<WasmOutlineRegion> Select(WasmBody body) =>
        new SuspendPathRegionSelector(Marker, Call).Select(body);

    private static WasmBody Decode(params byte[][] code) => new(new("f", Unary, Body(code)), WasmTargetLayout.Wasm32);

    // One i32 local after the parameter.
    private static byte[] Body(params byte[][] code) => [1, 1, I32, .. code.SelectMany(static part => part), 0x0B];

    private static byte[] Get(int local) => [0x20, (byte)local];

    private static byte[] Set(int local) => [0x21, (byte)local];

    private static byte[] Br(int label) => [0x0C, (byte)label];

    private static byte[] BrIf(int label) => [0x0D, (byte)label];

    private static byte[] Const(int value) => [0x41, (byte)value];
}
