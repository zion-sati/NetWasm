// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Wasm.Units;

namespace NetWasm.Compiler.Wasm.Tests.Units;

public sealed class WasmProtectedRegionScannerTests
{
    private const byte Unreachable = 0x00, Block = 0x02, Loop = 0x03, If = 0x04, Else = 0x05, Try = 0x06, CatchAll = 0x19,
        End = 0x0B, ReturnCall = 0x12, TryTable = 0x1F, Empty = 0x40, LocalGet = 0x20, I32Const = 0x41;

    [Fact]
    public void ATryTableOrALegacyTryIsAProtectedRegion()
    {
        Assert.False(Scan(Call(1)).HoldsTryTable);
        // try_table with one catch_all to label 0, in a block.
        Assert.True(Scan([Block, Empty, TryTable, Empty, 0x01, 0x02, 0x00], Call(1), [End, End]).HoldsTryTable);
        // try_table with no catch clause.
        Assert.True(Scan([TryTable, Empty, 0x00], Call(1), [End]).HoldsTryTable);
        Assert.True(Scan([Try, Empty], Call(1), [CatchAll, End]).HoldsTryTable);
    }

    [Fact]
    public void AnOpcodesByteInsideAnOperandIsNotOne()
    {
        // i32.const 31, 3 and 4 encode the try_table, loop and if bytes as operands.
        var facts = Scan([I32Const, TryTable, I32Const, Loop, I32Const, If, 0x1A, 0x1A, 0x1A], Call(1));
        Assert.False(facts.HoldsTryTable);
        Assert.Empty(facts.CalledInLoops);
        Assert.Empty(facts.CalledInArms);
    }

    [Fact]
    public void ACallIsInALoopWhileTheLoopIsOpen()
    {
        // call 1; loop call 2; block call 3 end; if call 4 else call 5 end end; call 6.
        var facts = Scan(Call(1), [Loop, Empty], Call(2), [Block, Empty], Call(3), [End, LocalGet, 0, If, Empty], Call(4),
            [Else], Call(5), [End, End], Call(6));
        Assert.Equal([2u, 3u, 4u, 5u], facts.CalledInLoops.Order());
    }

    [Fact]
    public void ACallInANestedLoopOrATailCallInALoopIsInALoop()
    {
        // loop loop call 1 end call 2 end; return_call 3 in a loop; return_call 4 outside.
        var facts = Scan([Loop, Empty, Loop, Empty], Call(1), [End], Call(2), [End, Loop, Empty, ReturnCall, 3, End,
            ReturnCall, 4]);
        Assert.Equal([1u, 2u, 3u], facts.CalledInLoops.Order());
    }

    [Fact]
    public void ACallOutsideEveryLoopIsNot()
    {
        // block loop end call 1 end: the loop closed before the call.
        Assert.Empty(Scan([Block, Empty, Loop, Empty, End], Call(1), [End, Unreachable]).CalledInLoops);
    }

    [Fact]
    public void ACallIsInAnArmWhileAnIfIsOpen()
    {
        // call 1; if call 2 else block call 3 end end; call 4; block if loop call 5 end end end; return_call 6 in an if.
        var facts = Scan(Call(1), [LocalGet, 0, If, Empty], Call(2), [Else, Block, Empty], Call(3), [End, End], Call(4),
            [Block, Empty, LocalGet, 0, If, Empty, Loop, Empty], Call(5), [End, End, End, LocalGet, 0, If, Empty,
            ReturnCall, 6, End]);
        Assert.Equal([2u, 3u, 5u, 6u], facts.CalledInArms.Order());
        Assert.Equal([5u], facts.CalledInLoops.Order());
    }

    [Fact]
    public void ACallInABlockOrALoopAloneIsNotInAnArm()
    {
        // block call 1 end; loop call 2 end; try_table call 3 end.
        var facts = Scan([Block, Empty], Call(1), [End, Loop, Empty], Call(2), [End, TryTable, Empty, 0x00], Call(3), [End]);
        Assert.Empty(facts.CalledInArms);
        Assert.True(facts.HoldsTryTable);
    }

    [Fact]
    public void AnUndecodableBodyIsRejected()
    {
        Assert.Throws<InvalidDataException>(() => new WasmProtectedRegionScanner().Scan(new byte[] { 0x00, 0x10 }));
    }

    private static byte[] Call(uint function) => [0x10, (byte)function];

    // A body with no locals: the code, then the end that closes it.
    private static WasmProtectedRegionFacts Scan(params byte[][] code)
    {
        var body = new List<byte> { 0x00 };
        foreach (var part in code) body.AddRange(part);
        body.Add(End);
        return new WasmProtectedRegionScanner().Scan(body.ToArray());
    }
}
