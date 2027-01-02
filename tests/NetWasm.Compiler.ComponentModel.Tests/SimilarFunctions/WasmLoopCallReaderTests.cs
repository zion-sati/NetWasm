// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Merging;
using NetWasm.Compiler.ComponentModel.SimilarFunctions;
using static NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions.SimilarFunctionModules;
using static NetWasm.Compiler.ComponentModel.Tests.WasmModuleBytes;

namespace NetWasm.Compiler.ComponentModel.Tests.SimilarFunctions;

public sealed class WasmLoopCallReaderTests
{
    private static readonly byte[] Loop = [0x03, 0x40], Block = [0x02, 0x40], If = [0x04, 0x40], TryTable = [0x1f, 0x40, 0], End = [0x0b];

    // A body's instructions start at 1, behind its locals. The loop's bytes run from its opcode to the end that closes it.
    [Fact]
    public void ACallInALoopRunsOnEveryTurn() =>
        Assert.Equal([new(3, 5), new(8, 5)], Read(Loop, Call(0), End, Loop, Call(1), End));

    [Fact]
    public void ACallOutsideALoopIsNotOne() =>
        Assert.Empty(Read(Call(0), Block, Call(0), End, Loop, End, Call(0)));

    [Fact]
    public void ATurnCanMissWhatStandsInAnIf() =>
        Assert.Equal([new(10, 12)], Read(Loop, Const(1), If, Call(0), End, Call(0), End));

    [Fact]
    public void ATurnCanMissTheRestOfABlockItBranchesOutOf() =>
        Assert.Equal([new(5, 18), new(14, 18), new(16, 18)], Read(Loop, Block, Call(0), Const(1), BranchIf(0), Call(0), End, Call(0), Call(0), End));

    // Both branches leave the one block, and nothing behind it is missed.
    [Fact]
    public void ABlockLeftTwiceIsClosedOnce() =>
        Assert.Equal([new(17, 19)], Read(Loop, Block, Const(1), BranchIf(0), Const(1), BranchIf(0), Call(0), End, [Nop], Call(0), End));

    [Fact]
    public void ATurnCanMissWhatStandsBehindABranchToTheNextOne() =>
        Assert.Equal([new(3, 11)], Read(Loop, Call(0), Const(1), BranchIf(0), Call(0), End));

    // A branch out of the loop, to a block around it or to the function's end, leaves no turn that goes on without the call.
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public void ABranchOutOfTheLoopHidesNoCall(byte label) =>
        Assert.Equal([new(9, 9)], Read(Block, Loop, Const(1), BranchIf(label), Call(0), End, End));

    [Theory]
    [InlineData(0x0c)]
    [InlineData(0x0d)]
    public void BothBranchesCount(byte opcode) =>
        Assert.Empty(Read(Loop, Block, Const(1), [opcode, 0], Call(0), End, End));

    // Label 0 is the block, 2 the function's end: as a listed target and as the default one.
    [Theory]
    [InlineData(new byte[] { 0x0e, 1, 2, 2 }, 1)]
    [InlineData(new byte[] { 0x0e, 1, 0, 2 }, 0)]
    [InlineData(new byte[] { 0x0e, 1, 2, 0 }, 0)]
    public void EveryTargetOfATableCounts(byte[] table, int calls) =>
        Assert.Equal(calls, Read(Loop, Block, Const(1), table, Call(0), End, End).Count);

    // The inner loop's next turn and the if around it change nothing for the outer loop's call, and the inner call runs on every turn of its own loop.
    [Fact]
    public void ACallBelongsToTheInnermostLoop() =>
        Assert.Equal([new(9, 9), new(17, 19)], Read(Loop, Const(1), If, Loop, Call(0), Const(1), BranchIf(0), End, End, Call(0), End));

    [Fact]
    public void ATryTableIsABlock() =>
        Assert.Equal([new(6, 17), new(14, 17)], Read(Loop, TryTable, Call(0), Const(1), BranchIf(0), [Nop], End, Call(0), [Nop], End));

    [Fact]
    public void RejectsAMissingModule() => Assert.Throws<ArgumentNullException>(() => new WasmLoopCallReader().Read(null!, default));

    private const byte Nop = 0x01;

    private static byte[] BranchIf(byte label) => [0x0d, label];

    private static IReadOnlyList<WasmLoopCall> Read(params byte[][] instructions)
    {
        var body = Content(Body([], instructions));
        return new WasmLoopCallReader().Read(body, new WasmMergeRange(0, body.Length));
    }
}
