// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

// Sum: the lanes added as a balanced tree of pairs. 8-bit and 16-bit lanes are first added by neighbors into 32-bit lanes, and
// their results are brought back into their type's range.
public sealed class SimdVectorSumIntrinsicEmitterTests
{
    [Theory]
    [InlineData("I32", "6a")]
    [InlineData("I64", "7c")]
    [InlineData("F32", "92")]
    [InlineData("F64", "a0")]
    public void WideLanesAreAddedAsATreeOfPairs(string lane, string add) =>
        Assert.Equal(Sum(lane, false, add) + ",set r", Run(true, lane, false, ResultOf(lane)));

    [Fact]
    public void FourLanesAreAddedPairwiseNotInARow() =>
        Assert.Equal("get 0,simd 1b 0,get 0,simd 1b 1,op 6a,get 0,simd 1b 2,get 0,simd 1b 3,op 6a,op 6a,set r",
            Run(true, "I32", false, CliValueKind.I4));

    [Theory]
    [InlineData("I8", "simd 7d,simd 7f", "c0")]
    [InlineData("I16", "simd 7f", "c1")]
    public void SignedNarrowSumsAreSignExtended(string lane, string pairs, string extend) =>
        Assert.Equal($"get 0,{pairs},set 0,{Sum("I32", false, "6a")},op {extend},set r", Run(true, lane, false, CliValueKind.I4));

    [Theory]
    [InlineData("I8", "simd 7d,simd 7f", "255")]
    [InlineData("I16", "simd 7f", "65535")]
    public void UnsignedNarrowSumsAreMaskedToTheirWidth(string lane, string pairs, string mask) =>
        Assert.Equal($"get 0,{pairs},set 0,{Sum("I32", true, "6a")},op 41 {mask},op 71,set r",
            Run(true, lane, true, CliValueKind.I4));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(false, "I32", false, CliValueKind.I4));

    private static CliValueKind ResultOf(string lane) => lane switch
    {
        "I64" => CliValueKind.I8,
        "F32" => CliValueKind.F4,
        "F64" => CliValueKind.F8,
        _ => CliValueKind.I4,
    };

    private static string Run(bool resolved, string lane, bool isUnsigned, CliValueKind result) =>
        EmitReturning(guard => new SimdVectorSumIntrinsicEmitter(guard), RuntimeIntrinsic.SimdSum, 1, resolved,
            Lanes(Shape(lane), isUnsigned), Scalar(result));
}
