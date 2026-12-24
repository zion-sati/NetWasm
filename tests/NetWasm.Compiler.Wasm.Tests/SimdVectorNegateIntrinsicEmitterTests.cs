// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

public sealed class SimdVectorNegateIntrinsicEmitterTests
{
    [Theory]
    [InlineData("I8", "61")]
    [InlineData("I16", "81")]
    [InlineData("I32", "a1")]
    [InlineData("I64", "c1")]
    [InlineData("F32", "e1")]
    [InlineData("F64", "ed")]
    public void EachLaneNegatesWithItsInstruction(string lane, string opcode) =>
        Assert.Equal($"get 0,simd {opcode},set 0", Run(true, lane));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(false, "I32"));

    private static string Run(bool resolved, string lane) =>
        Emit(guard => new SimdVectorNegateIntrinsicEmitter(guard), RuntimeIntrinsic.SimdNegate, 1, resolved, Lanes(Shape(lane)));
}
