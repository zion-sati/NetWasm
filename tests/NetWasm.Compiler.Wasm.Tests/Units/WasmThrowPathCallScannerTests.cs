// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class WasmThrowPathCallScannerTests
{
    private const byte Unreachable = 0x00, Block = 0x02, Loop = 0x03, If = 0x04, Else = 0x05, Throw = 0x08,
        Rethrow = 0x09, ThrowRef = 0x0A, End = 0x0B, Br = 0x0C, BrIf = 0x0D, BrTable = 0x0E, Return = 0x0F,
        ReturnCall = 0x12, TryTable = 0x1F, Empty = 0x40, LocalGet = 0x20, Drop = 0x1A;

    [Fact]
    public void ACallFollowedByAThrowOrTrapIsOnAThrowPath()
    {
        Assert.Equal([1u, 2u, 3u, 4u], Callees(
            Call(1), [Unreachable],
            Call(2), [Throw, 0x00],
            Call(3), [Rethrow, 0x00],
            Call(4), [LocalGet, 0x00, ThrowRef]));
    }

    [Fact]
    public void ACallThatCanReachTheBodysEndOrAReturnIsNot()
    {
        Assert.Empty(Callees(Call(1)));
        // Call 2, past the return, can only trap.
        Assert.Equal([2u], Callees(Call(1), [Return], Call(2), [Unreachable]));
        Assert.Equal([3u], Callees(Call(1), [ReturnCall, 0x09], Call(3), [Unreachable]));
    }

    [Fact]
    public void AnIfThrowsOnlyWhereBothArmsDo()
    {
        // if call 1 else call 2 end; unreachable: both arms join a trap.
        Assert.Equal([1u, 2u], Callees([LocalGet, 0, If, Empty], Call(1), [Else], Call(2), [End], [Unreachable]));
        // if call 1; unreachable else call 2 end: only the first arm throws.
        Assert.Equal([1u], Callees([LocalGet, 0, If, Empty], Call(1), [Unreachable, Else], Call(2), [End]));
        // call 3; if unreachable end: the if's missing else falls through to the end.
        Assert.Empty(Callees(Call(3), [LocalGet, 0, If, Empty, Unreachable, End]));
        // call 5; if call 6 else unreachable end: the first arm returns, so the if does not throw.
        Assert.Empty(Callees(Call(5), [LocalGet, 0, If, Empty], Call(6), [Else, Unreachable, End]));
        // call 4; if unreachable else unreachable end.
        Assert.Equal([4u], Callees(Call(4), [LocalGet, 0, If, Empty, Unreachable, Else, Unreachable, End]));
    }

    [Fact]
    public void ABranchTakesItsTargetsPath()
    {
        // block call 1; br 0 end unreachable: the block's end leads to the trap.
        Assert.Equal([1u], Callees([Block, Empty], Call(1), [Br, 0, End, Unreachable]));
        // block call 2; br_if 0; unreachable end: the branch leaves to the end, which returns.
        Assert.Empty(Callees([Block, Empty], Call(2), [LocalGet, 0, BrIf, 0, Unreachable, End]));
        // block block call 3; br_if 1; unreachable end unreachable end unreachable: both ways trap.
        Assert.Equal([3u], Callees([Block, Empty, Block, Empty], Call(3), [LocalGet, 0, BrIf, 1, Unreachable, End, Unreachable, End, Unreachable]));
        // block block call 4; br_table 0 1 end unreachable end: target 1, past the outer block, returns.
        Assert.Empty(Callees([Block, Empty, Block, Empty], Call(4), [LocalGet, 0, BrTable, 1, 0, 1, End, Unreachable, End]));
        // block block call 5; br_table 0 0 end unreachable end unreachable.
        Assert.Equal([5u], Callees([Block, Empty, Block, Empty], Call(5), [LocalGet, 0, BrTable, 1, 0, 0, End, Unreachable, End, Unreachable]));
        // A branch to the body's own label returns.
        Assert.Empty(Callees(Call(6), [Br, 0]));
    }

    [Fact]
    public void ABranchBackToALoopIsNotOnAThrowPath()
    {
        // loop call 1; br_if 0; end unreachable: a while (true) whose exit throws, with a continue.
        Assert.Empty(Callees([Loop, Empty], Call(1), [LocalGet, 0, BrIf, 0, End, Unreachable]));
        // loop call 2; unreachable end: no way back.
        Assert.Equal([2u], Callees([Loop, Empty], Call(2), [Unreachable, End]));
    }

    [Fact]
    public void ACalleeCalledBothWaysIsNot()
    {
        Assert.Equal([2u], Callees([LocalGet, 0, If, Empty], Call(1), [Unreachable, End], [LocalGet, 0, If, Empty], Call(2), [Unreachable, End], Call(1)));
        Assert.Empty(Callees([LocalGet, 0, If, Empty], Call(1), [Unreachable, End], Call(1)));
    }

    [Fact]
    public void ATryTableIsABlockWhoseCatchesAreNoPathOn()
    {
        // block try_table (catch_all 0) call 1; unreachable end end: the catch's branch is no path from the call.
        Assert.Equal([1u], Callees([Block, Empty, TryTable, Empty, 0x01, 0x02, 0x00], Call(1), [Unreachable, End, End]));
        // try_table call 2 end unreachable.
        Assert.Equal([2u], Callees([TryTable, Empty, 0x00], Call(2), [End, Unreachable]));
    }

    [Fact]
    public void ABodyWithTheLegacyExceptionInstructionsHasNone()
    {
        Assert.Empty(Callees([0x06, Empty], Call(1), [Unreachable, 0x19, End, Unreachable]));
    }

    [Fact]
    public void AnUndecodableInstructionThrows()
    {
        Assert.Throws<InvalidDataException>(() => new WasmThrowPathCallScanner().Callees(new byte[] { 0x00, 0x10 }));
        Assert.Throws<ArgumentException>("position", () => WasmIndexOperandScanner.BranchLabels(new byte[] { 0x00, Drop, End }, 1, []));
        Assert.Throws<ArgumentNullException>("labels", () => WasmIndexOperandScanner.BranchLabels(new byte[] { 0x00, Br, 0, End }, 1, null!));
    }

    private static byte[] Call(uint function) => [0x10, (byte)function];

    // A body with no locals: the code, then the end that closes it.
    private static uint[] Callees(params byte[][] code)
    {
        var body = new List<byte> { 0x00 };
        foreach (var part in code) body.AddRange(part);
        body.Add(End);
        return [.. new WasmThrowPathCallScanner().Callees(body.ToArray()).Order()];
    }
}
