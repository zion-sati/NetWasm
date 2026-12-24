// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

// Abs: signed and floating lanes take the lane's instruction; an unsigned lane is its own absolute value.
public sealed class SimdVectorAbsoluteIntrinsicEmitterTests
{
    [Theory]
    [InlineData("I8", "60")]
    [InlineData("I16", "80")]
    [InlineData("I32", "a0")]
    [InlineData("I64", "c0")]
    [InlineData("F32", "e0")]
    [InlineData("F64", "ec")]
    public void EachLaneTakesItsInstruction(string lane, string opcode) =>
        Assert.Equal($"get 0,simd {opcode},set 0", Run(true, lane, false));

    [Theory]
    [InlineData("I8")]
    [InlineData("I32")]
    [InlineData("I64")]
    public void AnUnsignedLaneIsLeftAsItIs(string lane) =>
        Assert.Equal("get 0,set 0", Run(true, lane, true));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(false, "I32", false));

    private static string Run(bool resolved, string lane, bool isUnsigned) =>
        Emit(guard => new SimdVectorAbsoluteIntrinsicEmitter(guard), RuntimeIntrinsic.SimdAbsolute, 1, resolved,
            Lanes(Shape(lane), isUnsigned));
}
