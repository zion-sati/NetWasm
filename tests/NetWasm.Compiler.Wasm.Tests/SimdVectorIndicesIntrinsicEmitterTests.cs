// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;

namespace NetWasm.Compiler.Wasm.Tests;

// Indices is a constant whose lanes hold their own numbers.
public sealed class SimdVectorIndicesIntrinsicEmitterTests
{
    [Theory]
    [InlineData("I8", "0 1 2 3 4 5 6 7 8 9 a b c d e f")]
    [InlineData("I16", "0 0 1 0 2 0 3 0 4 0 5 0 6 0 7 0")]
    [InlineData("I32", "0 0 0 0 1 0 0 0 2 0 0 0 3 0 0 0")]
    [InlineData("I64", "0 0 0 0 0 0 0 0 1 0 0 0 0 0 0 0")]
    [InlineData("F32", "0 0 0 0 0 0 80 3f 0 0 0 40 0 0 40 40")]
    [InlineData("F64", "0 0 0 0 0 0 0 0 0 0 0 0 0 0 f0 3f")]
    public void EachLaneHoldsItsNumber(string lane, string bytes) =>
        Assert.Equal($"simd bytes c {bytes},set r", Run(true, lane));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() => Assert.Equal("", Run(false, "I32"));

    private static string Run(bool resolved, string lane) =>
        Emit(guard => new SimdVectorIndicesIntrinsicEmitter(guard), RuntimeIntrinsic.SimdIndices, 0, resolved, Lanes(Shape(lane)));
}
