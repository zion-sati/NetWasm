// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Layout;
using static NetWasm.Compiler.ComponentModel.Tests.Layout.LoopLayoutModules;

namespace NetWasm.Compiler.ComponentModel.Tests.Layout;

public sealed class WasmLoopOperationsTests
{
    // What a loop that holds a value may have in it, and what the code in front of it may have for each instruction to
    // run only after the one before.
    [Theory]
    [InlineData(new byte[] { Nop }, true, true)]
    [InlineData(new byte[] { Block, Empty }, true, true)]
    [InlineData(new byte[] { If, Empty }, true, true)]
    [InlineData(new byte[] { BrIf, 0 }, true, true)]
    [InlineData(new byte[] { 0x28, 2, 0 }, true, true)]
    [InlineData(new byte[] { 0x36, 2, 0 }, true, true)]
    [InlineData(new byte[] { 0x3E, 2, 0 }, true, true)]
    [InlineData(new byte[] { 0xC4 }, true, true)]
    [InlineData(new byte[] { 0xFC, 7 }, true, true)] // i64.trunc_sat_f64_u
    [InlineData(new byte[] { 0xFD, 0, 0, 0 }, true, true)] // v128.load
    [InlineData(new byte[] { 0xFD, 87, 0, 0, 0 }, true, true)] // v128.load64_lane
    [InlineData(new byte[] { 0xFD, 92, 0, 0 }, true, true)] // v128.load32_zero
    [InlineData(new byte[] { 0xFD, 0x93, 0x02 }, true, true)] // the last relaxed operation
    [InlineData(new byte[] { 0x28, 0x42, 0, 0 }, false, false)] // i32.load that names its memory
    [InlineData(new byte[] { 0x36, 0x42, 0, 0 }, false, false)] // i32.store that names its memory
    [InlineData(new byte[] { Unreachable }, true, false)]
    [InlineData(new byte[] { Else }, true, false)]
    [InlineData(new byte[] { End }, true, false)]
    [InlineData(new byte[] { Br, 0 }, true, false)]
    [InlineData(new byte[] { BrTable, 0, 0 }, true, false)]
    [InlineData(new byte[] { Return }, true, false)]
    [InlineData(new byte[] { Loop, Empty }, false, false)]
    [InlineData(new byte[] { Call, 0 }, false, false)]
    [InlineData(new byte[] { CallIndirect, 0, 0 }, false, false)]
    [InlineData(new byte[] { 0x12, 0 }, false, false)] // return_call
    [InlineData(new byte[] { 0x3F, 0 }, false, false)] // memory.size
    [InlineData(new byte[] { 0x40, 0 }, false, false)] // memory.grow
    [InlineData(new byte[] { 0xFC, 8, 0, 0 }, false, false)] // memory.init
    [InlineData(new byte[] { 0xFC, 11, 0 }, false, false)] // memory.fill
    [InlineData(new byte[] { 0xFD, 11, 0, 0 }, false, false)] // v128.store
    [InlineData(new byte[] { 0xFD, 88, 0, 0, 0 }, false, false)] // v128.store8_lane
    [InlineData(new byte[] { 0xFD, 91, 0, 0, 0 }, false, false)] // v128.store64_lane
    [InlineData(new byte[] { 0xFD, 0x94, 0x02 }, false, false)] // after the last known vector operation
    [InlineData(new byte[] { 0xFE, 0x17, 2, 0 }, false, false)] // i32.atomic.store
    public void OnlyKnownInstructionsAreInTheList(byte[] code, bool inLoop, bool runsOn)
    {
        var instruction = new WasmBodyInstruction(0, code.Length, code[0]);

        Assert.Equal(inLoop, WasmLoopOperations.Contains(code, instruction));
        Assert.Equal(runsOn, WasmLoopOperations.RunsOn(code, instruction));
    }

    // Computing an address early shows nothing: no division, no load and no comparison.
    [Fact]
    public void AnAddressUsesTheseOperations()
    {
        byte[] allowed =
        [
            0x6A, 0x6B, 0x6C, 0x71, 0x72, 0x73, 0x74, 0x75, 0x76, 0x7C, 0x7D, 0x7E, 0x83, 0x84, 0x85, 0x86, 0x87, 0x88, 0xA7, 0xAC, 0xAD,
        ];

        Assert.Equal(allowed, Enumerable.Range(0, 256).Select(static opcode => (byte)opcode).Where(WasmAddressOperations.Contains));
    }

    // Not the integer divisions and the truncations that trap.
    [Fact]
    public void ThesePureInstructionsCannotTrap()
    {
        byte[] trapping = [0x6D, 0x6E, 0x6F, 0x70, 0x7F, 0x80, 0x81, 0x82, 0xA8, 0xA9, 0xAA, 0xAB, 0xAE, 0xAF, 0xB0, 0xB1];

        Assert.Equal(trapping, Enumerable.Range(0x41, 0xC4 - 0x40).Select(static opcode => (byte)opcode)
            .Where(static opcode => !WasmPureNumerics.Contains(opcode)));
        Assert.False(WasmPureNumerics.Contains(0x40));
        Assert.False(WasmPureNumerics.Contains(0xC5));
    }

    [Theory]
    [InlineData(0x28, 4, false, true, I32)]
    [InlineData(0x29, 8, false, true, I64)]
    [InlineData(0x2A, 4, false, true, 0x7D)]
    [InlineData(0x2B, 8, false, true, 0x7C)]
    [InlineData(0x2C, 1, false, false, I32)]
    [InlineData(0x2F, 2, false, false, I32)]
    [InlineData(0x30, 1, false, false, I64)]
    [InlineData(0x33, 2, false, false, I64)]
    [InlineData(0x35, 4, false, false, I64)]
    [InlineData(0x36, 4, true, true, I32)]
    [InlineData(0x37, 8, true, true, I64)]
    [InlineData(0x38, 4, true, true, 0x7D)]
    [InlineData(0x39, 8, true, true, 0x7C)]
    [InlineData(0x3A, 1, true, false, I32)]
    [InlineData(0x3B, 2, true, false, I32)]
    [InlineData(0x3C, 1, true, false, I64)]
    [InlineData(0x3D, 2, true, false, I64)]
    [InlineData(0x3E, 4, true, false, I64)]
    public void AScalarAccessIsReadWithItsOffset(byte opcode, int width, bool stores, bool whole, byte type)
    {
        Assert.Equal(new WasmMemoryAccess(opcode, width, stores, whole, type, 300), Decode(opcode, 2, 0xAC, 0x02));
        // An offset of a 64-bit memory.
        Assert.Equal(1UL << 35, Decode(opcode, 2, 0x80, 0x80, 0x80, 0x80, 0x80, 0x01)!.Value.StaticOffset);
        // One that names its memory.
        Assert.Null(Decode(opcode, 0x42, 1, 0));
    }

    [Fact]
    public void NoOtherInstructionIsAnAccess()
    {
        Assert.Null(Decode(0x27, 0, 0));
        Assert.Null(Decode(0x3F, 0));
    }

    private static WasmMemoryAccess? Decode(params byte[] code) => WasmMemoryAccessDecoder.Decode(code, new(0, code.Length, code[0]));
}
