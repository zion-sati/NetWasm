// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;

namespace NetWasm.Compiler.Wasm.Tests;

// Narrow truncates each lane, so it keeps the low half of every lane of both vectors; Wasm's narrowing instructions
// saturate instead.
public sealed class SimdVectorNarrowIntrinsicEmitterTests
{
    // Each lane's low half, the even bytes, halfwords or words of the two vectors joined.
    [Theory]
    [InlineData("I16", "get 0,get 1,shuffle 0 2 4 6 8 10 12 14 16 18 20 22 24 26 28 30,set 0")]
    [InlineData("I32", "get 0,get 1,shuffle 0 1 4 5 8 9 12 13 16 17 20 21 24 25 28 29,set 0")]
    [InlineData("I64", "get 0,get 1,shuffle 0 1 2 3 8 9 10 11 16 17 18 19 24 25 26 27,set 0")]
    public void IntegerLanesKeepTheirLowHalves(string lane, string expected) =>
        Assert.Equal(expected, Run(true, Lanes(Shape(lane))));

    // Doubles are demoted (a pair of floats each, the upper two zero), then the two low pairs joined.
    [Fact]
    public void DoublesAreDemotedAndJoined() =>
        Assert.Equal("get 0,simd 5e,get 1,simd 5e,shuffle 0 1 2 3 4 5 6 7 16 17 18 19 20 21 22 23,set 0",
            Run(true, Lanes(SimdLaneShape.F64)));

    [Theory]
    [InlineData("I8")]
    [InlineData("F32")]
    public void ALaneWithNoNarrowingHasNoLowering(string lane)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Run(true, Lanes(Shape(lane))));

        Assert.Contains("has no lowering", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(false, Lanes(SimdLaneShape.I16)));

    private static string Run(bool resolved, SimdVectorLanes lanes) => Emit(guard => new SimdVectorNarrowIntrinsicEmitter(guard),
        RuntimeIntrinsic.SimdNarrow, 2, resolved, lanes);
}
