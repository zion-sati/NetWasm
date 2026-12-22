// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

// ToScalar: the first lane, extracted with the lane's own signedness.
public sealed class SimdVectorToScalarIntrinsicEmitterTests
{
    [Theory]
    [InlineData("I8", false, CliValueKind.I4, "15")]
    [InlineData("I8", true, CliValueKind.I4, "16")]
    [InlineData("I16", false, CliValueKind.I4, "18")]
    [InlineData("I16", true, CliValueKind.I4, "19")]
    [InlineData("I32", false, CliValueKind.I4, "1b")]
    [InlineData("I64", false, CliValueKind.I8, "1d")]
    [InlineData("F32", false, CliValueKind.F4, "1f")]
    [InlineData("F64", false, CliValueKind.F8, "21")]
    public void TheFirstLaneIsExtractedWithTheLanesInstruction(string lane, bool isUnsigned, CliValueKind result, string opcode) =>
        Assert.Equal($"get 0,simd {opcode} 0,set r", Run(true, lane, isUnsigned, result));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(false, "I32", false, CliValueKind.I4));

    private static string Run(bool resolved, string lane, bool isUnsigned, CliValueKind result) =>
        EmitReturning(guard => new SimdVectorToScalarIntrinsicEmitter(guard), RuntimeIntrinsic.SimdToScalar, 1, resolved,
            Lanes(Shape(lane), isUnsigned), Scalar(result));
}
