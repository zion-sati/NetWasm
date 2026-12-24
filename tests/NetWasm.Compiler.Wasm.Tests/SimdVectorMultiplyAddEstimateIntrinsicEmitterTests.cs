// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

// MultiplyAddEstimate: the product rounds before the addend is added, as Wasm SIMD has no fused multiply-add.
public sealed class SimdVectorMultiplyAddEstimateIntrinsicEmitterTests
{
    [Theory]
    [InlineData("F32", "e6", "e4")]
    [InlineData("F64", "f2", "f0")]
    public void TheProductIsAddedToTheThirdVector(string lane, string multiply, string add) =>
        Assert.Equal($"get 0,get 1,simd {multiply},get 2,simd {add},set 0", Run(true, lane));

    [Fact]
    public void AScalarOperandIsBroadcastBeforeTheProduct() =>
        Assert.Equal("get 0,get 1,simd 13,simd e6,get 2,simd e4,set 0", Run(true, "F32", Scalar(CliValueKind.F4)));

    [Fact]
    public void ByteLanesMultiplyAsTheMultiplyEmitterDoesBeforeTheAddend() =>
        Assert.Equal("get 0,get 1,simd 9e,get 0,get 1,simd 9f,shuffle 0 2 4 6 8 10 12 14 16 18 20 22 24 26 28 30,get 2,simd 6e,set 0",
            Run(true, "I8"));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(false, "F32"));

    private static string Run(bool resolved, string lane, CliTypeIdentity? second = null) =>
        Emit(guard => new SimdVectorMultiplyAddEstimateIntrinsicEmitter(guard), RuntimeIntrinsic.SimdMultiplyAddEstimate, 3,
            resolved, Lanes(Shape(lane)), null, second);
}
