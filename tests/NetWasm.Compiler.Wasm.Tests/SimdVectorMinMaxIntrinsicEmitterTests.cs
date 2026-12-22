// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

// Min and Max take the lane's instruction, except 64-bit integer lanes, which have none and select by comparison.
public sealed class SimdVectorMinMaxIntrinsicEmitterTests
{
    [Theory]
    [InlineData(false, "I8", false, "76")]
    [InlineData(false, "I8", true, "77")]
    [InlineData(false, "I16", false, "96")]
    [InlineData(false, "I16", true, "97")]
    [InlineData(false, "I32", false, "b6")]
    [InlineData(false, "I32", true, "b7")]
    [InlineData(false, "F32", false, "e8")]
    [InlineData(false, "F64", false, "f4")]
    [InlineData(true, "I8", false, "78")]
    [InlineData(true, "I8", true, "79")]
    [InlineData(true, "I16", false, "98")]
    [InlineData(true, "I16", true, "99")]
    [InlineData(true, "I32", false, "b8")]
    [InlineData(true, "I32", true, "b9")]
    [InlineData(true, "F32", false, "e9")]
    [InlineData(true, "F64", false, "f5")]
    public void TheLanesInstructionTakesTheSmallerOrLarger(bool maximum, string lane, bool isUnsigned, string opcode) =>
        Assert.Equal($"get 0,get 1,simd {opcode},set 0", Run(maximum, true, lane, isUnsigned));

    // The mask is a comparison of the two vectors, and the lanes it selects come from the first.
    [Theory]
    [InlineData(false, "d8")]
    [InlineData(true, "d9")]
    public void SixtyFourBitIntegerLanesSelectByComparison(bool maximum, string comparison) =>
        Assert.Equal($"get 0,get 1,get 0,get 1,simd {comparison},simd 52,set 0", Run(maximum, true, "I64", false));

    // Wasm compares 64-bit lanes only as signed, so an unsigned comparison flips each operand's sign bit first.
    [Theory]
    [InlineData(false, "d8")]
    [InlineData(true, "d9")]
    public void UnsignedSixtyFourBitLanesCompareWithTheirSignBitsFlipped(bool maximum, string comparison)
    {
        const string flip = "simd bytes c 0 0 0 0 0 0 0 80 0 0 0 0 0 0 0 80,simd 51";

        Assert.Equal($"get 0,get 1,get 0,{flip},get 1,{flip},simd {comparison},simd 52,set 0", Run(maximum, true, "I64", true));
    }

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(false, false, "I32", false));

    private static string Run(bool maximum, bool resolved, string lane, bool isUnsigned) =>
        Emit(guard => new SimdVectorMinMaxIntrinsicEmitter(guard),
            maximum ? RuntimeIntrinsic.SimdMaximum : RuntimeIntrinsic.SimdMinimum, 2, resolved, Lanes(Shape(lane), isUnsigned));
}
