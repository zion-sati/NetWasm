// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

// ExtractMostSignificantBits: the lane width's bitmask instruction; floating lanes use the integer lanes of their width.
public sealed class SimdVectorExtractMostSignificantBitsIntrinsicEmitterTests
{
    [Theory]
    [InlineData("I8", "64")]
    [InlineData("I16", "84")]
    [InlineData("I32", "a4")]
    [InlineData("I64", "c4")]
    [InlineData("F32", "a4")]
    [InlineData("F64", "c4")]
    public void TheLaneWidthsBitmaskInstructionYieldsAnInt(string lane, string opcode) =>
        Assert.Equal($"get 0,simd {opcode},set r", Run(true, lane));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(false, "I32"));

    private static string Run(bool resolved, string lane) =>
        EmitReturning(guard => new SimdVectorExtractMostSignificantBitsIntrinsicEmitter(guard),
            RuntimeIntrinsic.SimdExtractMostSignificantBits, 1, resolved, Lanes(Shape(lane)), Scalar(CliValueKind.I4));
}
