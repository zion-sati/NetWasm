// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;

namespace NetWasm.Compiler.Wasm.Tests;

// NarrowWithSaturation between integer lanes: a lane outside the narrower type's range becomes the nearest value inside it.
public sealed class SimdVectorNarrowSaturateIntrinsicEmitterTests
{
    private const string LowWords = "get 0,get 1,shuffle 0 1 2 3 8 9 10 11 16 17 18 19 24 25 26 27";
    private const string HighWords = "get 0,get 1,shuffle 4 5 6 7 12 13 14 15 20 21 22 23 28 29 30 31";

    [Theory]
    [InlineData("I16", "get 0,get 1,simd 65,set 0")]
    [InlineData("I32", "get 0,get 1,simd 85,set 0")]
    public void SignedLanesNarrowWithOneInstruction(string lane, string expected) => Assert.Equal(expected, Run(true, lane, false));

    // Wasm's unsigned narrowing reads signed lanes, so each lane is first limited to the maximum of the narrower type.
    [Theory]
    [InlineData("I16", "simd bytes c ff 0 ff 0 ff 0 ff 0 ff 0 ff 0 ff 0 ff 0", "simd 97", "simd 66")]
    [InlineData("I32", "simd bytes c ff ff 0 0 ff ff 0 0 ff ff 0 0 ff ff 0 0", "simd b7", "simd 86")]
    public void UnsignedLanesAreLimitedBeforeTheyNarrow(string lane, string maximum, string minimum, string narrow) =>
        Assert.Equal($"get 0,{maximum},{minimum},get 1,{maximum},{minimum},{narrow},set 0", Run(true, lane, true));

    // The low words where the high words repeat their sign, else the largest or smallest value by the high words' sign.
    [Fact]
    public void SignedLongsKeepTheirLowWordsWhereTheyFit() =>
        Assert.Equal($"{LowWords},{HighWords},set 1,set 0,get 0,get 1,op 41 31,simd ac," +
            "simd bytes c ff ff ff 7f ff ff ff 7f ff ff ff 7f ff ff ff 7f,simd 51,get 1,get 0,op 41 31,simd ac,simd 37,simd 52,set 0",
            Run(true, "I64", false));

    [Fact]
    public void UnsignedLongsWithAHighWordGetEveryBit() =>
        Assert.Equal($"{LowWords},{HighWords},simd bytes c 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0 0,simd 38,simd 50,set 0",
            Run(true, "I64", true));

    [Theory]
    [InlineData("I8")]
    [InlineData("F64")]
    public void ALaneWithNoSaturatingNarrowingHasNoLowering(string lane)
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Run(true, lane, false));

        Assert.Contains("has no lowering", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() => Assert.Equal("", Run(false, "I16", false));

    private static string Run(bool resolved, string lane, bool isUnsigned) =>
        Emit(guard => new SimdVectorNarrowSaturateIntrinsicEmitter(guard), RuntimeIntrinsic.SimdNarrowSaturate, 2, resolved,
            Lanes(Shape(lane), isUnsigned));
}
