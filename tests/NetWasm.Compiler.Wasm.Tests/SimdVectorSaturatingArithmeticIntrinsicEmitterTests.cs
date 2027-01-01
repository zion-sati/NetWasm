// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;

namespace NetWasm.Compiler.Wasm.Tests;

// AddSaturate and SubtractSaturate: a result outside the lane's range becomes the nearest value inside it.
public sealed class SimdVectorSaturatingArithmeticIntrinsicEmitterTests
{
    private const string SignBits = "simd bytes c 0 0 0 0 0 0 0 80 0 0 0 0 0 0 0 80";

    [Theory]
    [InlineData("I8", false, "6f", "72")]
    [InlineData("I8", true, "70", "73")]
    [InlineData("I16", false, "8f", "92")]
    [InlineData("I16", true, "90", "93")]
    public void NarrowLanesSaturateWithOneInstruction(string lane, bool isUnsigned, string add, string subtract)
    {
        Assert.Equal($"get 0,get 1,simd {add},set 0", Add(lane, isUnsigned));
        Assert.Equal($"get 0,get 1,simd {subtract},set 0", Subtract(lane, isUnsigned));
    }

    [Theory]
    [InlineData("F32", "e4", "e5")]
    [InlineData("F64", "f0", "f1")]
    public void FloatingLanesHaveNothingToSaturate(string lane, string add, string subtract)
    {
        Assert.Equal($"get 0,get 1,simd {add},set 0", Add(lane, false));
        Assert.Equal($"get 0,get 1,simd {subtract},set 0", Subtract(lane, false));
    }

    // min(left, ~right) + right and max(left, right) - right.
    [Fact]
    public void UnsignedWordsAreLimitedSoTheyCannotOverflow()
    {
        Assert.Equal("get 0,get 1,simd 4d,simd b7,get 1,simd ae,set 0", Add("I32", true));
        Assert.Equal("get 0,get 1,simd b9,get 1,simd b1,set 0", Subtract("I32", true));
    }

    // A sum gets every bit where left is above ~right, a difference loses every bit where right is above left.
    [Fact]
    public void UnsignedLongsAreMaskedWhereTheyOverflow()
    {
        Assert.Equal($"get 0,get 1,simd ce,get 0,{SignBits},simd 51,get 1," +
            "simd bytes c ff ff ff ff ff ff ff 7f ff ff ff ff ff ff ff 7f,simd 51,simd d9,simd 50,set 0", Add("I64", true));
        Assert.Equal($"get 0,get 1,simd d1,get 1,{SignBits},simd 51,get 0,{SignBits},simd 51,simd d9,simd 4f,set 0",
            Subtract("I64", true));
    }

    // Overflow is where the sign of right disagrees with left above the sum, or with the difference above left.
    [Theory]
    [InlineData("I32", 31, "ac", "ae", "b1", "3b", "simd bytes c 0 0 0 80 0 0 0 80 0 0 0 80 0 0 0 80")]
    [InlineData("I64", 63, "cc", "ce", "d1", "d9", SignBits)]
    public void WideSignedLanesTakeTheLimitWhereTheyOverflow(
        string lane, int bits, string shift, string add, string subtract, string greater, string signs)
    {
        var limit = $"get 1,op 41 {bits},simd {shift},{signs},simd 51,get 1,get 0,simd 52,set 0";

        Assert.Equal($"get 1,op 41 {bits},simd {shift},get 0,get 1,simd {add},set 1,get 0,get 1,simd {greater},simd 51,set 0,{limit}",
            Add(lane, false));
        Assert.Equal($"get 1,op 41 {bits},simd {shift},get 0,get 1,simd {subtract},set 1,get 1,get 0,simd {greater},simd 51,set 0,{limit}",
            Subtract(lane, false));
    }

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(RuntimeIntrinsic.SimdAddSaturate, false, "I32", false));

    private static string Add(string lane, bool isUnsigned) => Run(RuntimeIntrinsic.SimdAddSaturate, true, lane, isUnsigned);

    private static string Subtract(string lane, bool isUnsigned) =>
        Run(RuntimeIntrinsic.SimdSubtractSaturate, true, lane, isUnsigned);

    private static string Run(RuntimeIntrinsic intrinsic, bool resolved, string lane, bool isUnsigned) =>
        Emit(guard => new SimdVectorSaturatingArithmeticIntrinsicEmitter(guard), intrinsic, 2, resolved,
            Lanes(Shape(lane), isUnsigned));
}
