// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

// The inequality operator: equality in every lane, negated.
public sealed class SimdVectorNotEqualsAllIntrinsicEmitterTests
{
    [Theory]
    [InlineData("I8", "23", "63")]
    [InlineData("I16", "2d", "83")]
    [InlineData("I32", "37", "a3")]
    [InlineData("I64", "d6", "c3")]
    [InlineData("F32", "41", "a3")]
    [InlineData("F64", "47", "c3")]
    public void TheAllEqualResultIsNegated(string lane, string equal, string allTrue) =>
        Assert.Equal($"get 0,get 1,simd {equal},simd {allTrue},op 45,set r", Run(true, lane));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(false, "I32"));

    private static string Run(bool resolved, string lane) =>
        EmitReturning(guard => new SimdVectorNotEqualsAllIntrinsicEmitter(guard), RuntimeIntrinsic.SimdNotEqualsAll, 2,
            resolved, Lanes(Shape(lane)), Scalar(CliValueKind.I4));
}
