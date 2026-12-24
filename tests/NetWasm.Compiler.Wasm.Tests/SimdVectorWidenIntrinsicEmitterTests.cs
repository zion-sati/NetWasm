// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;

namespace NetWasm.Compiler.Wasm.Tests;

// WidenLower and WidenUpper: the lower or upper half of the lanes, each extended to twice its width, signed or unsigned
// as its lane is; floats are promoted.
public sealed class SimdVectorWidenIntrinsicEmitterTests
{
    // The sub-opcodes of i16x8.extend, i32x4.extend and i64x2.extend, low and high, signed and unsigned (0x87 to 0x8a, 0xa7 to 0xaa, 0xc7 to 0xca).
    [Theory]
    [InlineData("I8", false, false, "get 0,simd 87,set 0")]
    [InlineData("I8", true, false, "get 0,simd 88,set 0")]
    [InlineData("I8", false, true, "get 0,simd 89,set 0")]
    [InlineData("I8", true, true, "get 0,simd 8a,set 0")]
    [InlineData("I16", false, false, "get 0,simd a7,set 0")]
    [InlineData("I16", true, false, "get 0,simd a8,set 0")]
    [InlineData("I16", false, true, "get 0,simd a9,set 0")]
    [InlineData("I16", true, true, "get 0,simd aa,set 0")]
    [InlineData("I32", false, false, "get 0,simd c7,set 0")]
    [InlineData("I32", true, false, "get 0,simd c8,set 0")]
    [InlineData("I32", false, true, "get 0,simd c9,set 0")]
    [InlineData("I32", true, true, "get 0,simd ca,set 0")]
    public void IntegerLanesAreExtended(string lane, bool upper, bool isUnsigned, string expected) =>
        Assert.Equal(expected, Run(upper, true, Lanes(Shape(lane), isUnsigned)));

    [Fact]
    public void TheLowerFloatsArePromoted() =>
        Assert.Equal("get 0,simd 5f,set 0", Run(false, true, Lanes(SimdLaneShape.F32)));

    // The upper two floats are moved down first.
    [Fact]
    public void TheUpperFloatsAreMovedDownAndPromoted() =>
        Assert.Equal("get 0,get 0,shuffle 8 9 10 11 12 13 14 15 8 9 10 11 12 13 14 15,simd 5f,set 0",
            Run(true, true, Lanes(SimdLaneShape.F32)));

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ALaneWithNothingWiderHasNoLowering(bool upper)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Run(upper, true, Lanes(SimdLaneShape.I64)));

        Assert.Contains("has no lowering", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(false, false, Lanes(SimdLaneShape.I8)));

    private static string Run(bool upper, bool resolved, SimdVectorLanes lanes) =>
        Emit(guard => new SimdVectorWidenIntrinsicEmitter(guard),
            upper ? RuntimeIntrinsic.SimdWidenUpper : RuntimeIntrinsic.SimdWidenLower, 1, resolved, lanes);
}
