// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

// Floor, Ceiling, Truncate and Round: floating lanes in one instruction; integer lanes are whole already.
public sealed class SimdVectorRoundingIntrinsicEmitterTests
{
    [Theory]
    [InlineData(RuntimeIntrinsic.SimdCeiling, "F32", "67")]
    [InlineData(RuntimeIntrinsic.SimdFloor, "F32", "68")]
    [InlineData(RuntimeIntrinsic.SimdTruncate, "F32", "69")]
    [InlineData(RuntimeIntrinsic.SimdRound, "F32", "6a")]
    [InlineData(RuntimeIntrinsic.SimdCeiling, "F64", "74")]
    [InlineData(RuntimeIntrinsic.SimdFloor, "F64", "75")]
    [InlineData(RuntimeIntrinsic.SimdTruncate, "F64", "7a")]
    [InlineData(RuntimeIntrinsic.SimdRound, "F64", "94")]
    public void FloatingLanesRoundWithTheOperationsInstruction(RuntimeIntrinsic intrinsic, string lane, string opcode) =>
        Assert.Equal($"get 0,simd {opcode},set 0", Run(intrinsic, true, lane));

    [Theory]
    [InlineData(RuntimeIntrinsic.SimdFloor, "I32")]
    [InlineData(RuntimeIntrinsic.SimdRound, "I8")]
    [InlineData(RuntimeIntrinsic.SimdTruncate, "I64")]
    public void IntegerLanesAreReturnedAsTheyAre(RuntimeIntrinsic intrinsic, string lane) =>
        Assert.Equal("get 0,set 0", Run(intrinsic, true, lane));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(RuntimeIntrinsic.SimdFloor, false, "F32"));

    private static string Run(RuntimeIntrinsic intrinsic, bool resolved, string lane) =>
        Emit(guard => new SimdVectorRoundingIntrinsicEmitter(guard), intrinsic, 1, resolved, Lanes(Shape(lane)));
}
