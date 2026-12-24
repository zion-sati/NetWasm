// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

// Multiply: either operand may be a scalar that every lane multiplies by; 8-bit lanes multiply as 16-bit and keep the low byte.
public sealed class SimdVectorMultiplyIntrinsicEmitterTests
{
    private const string EvenBytes = "shuffle 0 2 4 6 8 10 12 14 16 18 20 22 24 26 28 30";

    [Theory]
    [InlineData("I16", "95")]
    [InlineData("I32", "b5")]
    [InlineData("I64", "d5")]
    [InlineData("F32", "e6")]
    [InlineData("F64", "f2")]
    public void TwoVectorsMultiplyLaneByLane(string lane, string opcode) =>
        Assert.Equal($"get 0,get 1,simd {opcode},set 0", Run(true, lane));

    [Theory]
    [InlineData("I32", CliValueKind.I4, "b5")]
    [InlineData("I64", CliValueKind.I8, "d5")]
    [InlineData("F32", CliValueKind.F4, "e6")]
    [InlineData("F64", CliValueKind.F8, "f2")]
    public void AScalarSecondIsBroadcastToEveryLane(string lane, CliValueKind kind, string opcode) =>
        Assert.Equal($"get 0,get 1,simd {Splat(lane)},simd {opcode},set 0", Run(true, lane, null, Scalar(kind)));

    [Theory]
    [InlineData("I32", CliValueKind.I4, "b5")]
    [InlineData("F64", CliValueKind.F8, "f2")]
    public void AScalarFirstIsBroadcastToEveryLane(string lane, CliValueKind kind, string opcode) =>
        Assert.Equal($"get 0,simd {Splat(lane)},get 1,simd {opcode},set r", Run(true, lane, Scalar(kind), null));

    // The low and the high products of the bytes widened to 16 bits, and the even bytes of the two joined.
    [Fact]
    public void ByteLanesMultiplyWidenedAndKeepTheLowByte() =>
        Assert.Equal($"get 0,get 1,simd 9e,get 0,get 1,simd 9f,{EvenBytes},set 0", Run(true, "I8"));

    [Fact]
    public void AScalarByteOperandIsBroadcastEachTimeItIsRead() =>
        Assert.Equal($"get 0,get 1,simd f,simd 9e,get 0,get 1,simd f,simd 9f,{EvenBytes},set 0",
            Run(true, "I8", null, Scalar(CliValueKind.I4)));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(false, "I32"));

    private static string Run(bool resolved, string lane, CliTypeIdentity? first = null, CliTypeIdentity? second = null) =>
        Emit(guard => new SimdVectorMultiplyIntrinsicEmitter(guard), RuntimeIntrinsic.SimdMultiply, 2, resolved,
            Lanes(Shape(lane)), first, second);
}
