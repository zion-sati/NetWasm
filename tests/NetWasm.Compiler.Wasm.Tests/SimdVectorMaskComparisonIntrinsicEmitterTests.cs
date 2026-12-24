// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

// The mask of the lanes where a comparison holds: each comparison and lane shape has its own instruction, and an unsigned
// 64-bit comparison, which Wasm has no instruction for, compares signed after both operands' sign bits are flipped.
public sealed class SimdVectorMaskComparisonIntrinsicEmitterTests
{
    private const string FlipSignBits = "simd bytes c 0 0 0 0 0 0 0 80 0 0 0 0 0 0 0 80,simd 51";

    [Theory]
    [InlineData("Equal", "I8", false, "23")]
    [InlineData("Equal", "I16", false, "2d")]
    [InlineData("Equal", "I32", false, "37")]
    [InlineData("Equal", "I64", false, "d6")]
    [InlineData("Equal", "F32", false, "41")]
    [InlineData("Equal", "F64", false, "47")]
    [InlineData("LessThan", "I8", false, "25")]
    [InlineData("LessThan", "I8", true, "26")]
    [InlineData("LessThan", "I16", false, "2f")]
    [InlineData("LessThan", "I16", true, "30")]
    [InlineData("LessThan", "I32", false, "39")]
    [InlineData("LessThan", "I32", true, "3a")]
    [InlineData("LessThan", "I64", false, "d8")]
    [InlineData("LessThan", "F32", false, "43")]
    [InlineData("LessThan", "F64", false, "49")]
    [InlineData("GreaterThan", "I8", false, "27")]
    [InlineData("GreaterThan", "I8", true, "28")]
    [InlineData("GreaterThan", "I16", false, "31")]
    [InlineData("GreaterThan", "I16", true, "32")]
    [InlineData("GreaterThan", "I32", false, "3b")]
    [InlineData("GreaterThan", "I32", true, "3c")]
    [InlineData("GreaterThan", "I64", false, "d9")]
    [InlineData("GreaterThan", "F32", false, "44")]
    [InlineData("GreaterThan", "F64", false, "4a")]
    [InlineData("LessOrEqual", "I8", false, "29")]
    [InlineData("LessOrEqual", "I8", true, "2a")]
    [InlineData("LessOrEqual", "I16", false, "33")]
    [InlineData("LessOrEqual", "I16", true, "34")]
    [InlineData("LessOrEqual", "I32", false, "3d")]
    [InlineData("LessOrEqual", "I32", true, "3e")]
    [InlineData("LessOrEqual", "I64", false, "da")]
    [InlineData("LessOrEqual", "F32", false, "45")]
    [InlineData("LessOrEqual", "F64", false, "4b")]
    [InlineData("GreaterOrEqual", "I8", false, "2b")]
    [InlineData("GreaterOrEqual", "I8", true, "2c")]
    [InlineData("GreaterOrEqual", "I16", false, "35")]
    [InlineData("GreaterOrEqual", "I16", true, "36")]
    [InlineData("GreaterOrEqual", "I32", false, "3f")]
    [InlineData("GreaterOrEqual", "I32", true, "40")]
    [InlineData("GreaterOrEqual", "I64", false, "db")]
    [InlineData("GreaterOrEqual", "F32", false, "46")]
    [InlineData("GreaterOrEqual", "F64", false, "4c")]
    public void EachComparisonUsesItsLaneShapesInstruction(string comparison, string lane, bool isUnsigned, string opcode) =>
        Assert.Equal($"get 0,get 1,simd {opcode},set 0", Run(comparison, true, lane, isUnsigned));

    [Theory]
    [InlineData("LessThan", "d8")]
    [InlineData("GreaterThan", "d9")]
    [InlineData("LessOrEqual", "da")]
    [InlineData("GreaterOrEqual", "db")]
    public void UnsignedSixtyFourBitLanesCompareSignedWithTheirSignBitsFlipped(string comparison, string opcode) =>
        Assert.Equal($"get 0,{FlipSignBits},get 1,{FlipSignBits},simd {opcode},set 0", Run(comparison, true, "I64", true));

    [Fact]
    public void EqualityOfUnsignedSixtyFourBitLanesNeedsNoFlip() =>
        Assert.Equal("get 0,get 1,simd d6,set 0", Run("Equal", true, "I64", true));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run("LessThan", false, "I32", false));

    private static string Run(string comparison, bool resolved, string lane, bool isUnsigned) =>
        Emit(guard => new SimdVectorMaskComparisonIntrinsicEmitter(guard, new FixedSimdComparison(Enum.Parse<SimdComparison>(comparison))),
            RuntimeIntrinsic.SimdEquals, 2, resolved, Lanes(Shape(lane), isUnsigned));
}
