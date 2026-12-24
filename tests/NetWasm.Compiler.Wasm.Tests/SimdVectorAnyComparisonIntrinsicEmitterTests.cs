// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

// Whether a comparison holds in any lane: the comparison's mask, then the any-true instruction.
public sealed class SimdVectorAnyComparisonIntrinsicEmitterTests
{
    [Theory]
    [InlineData("I8", "23")]
    [InlineData("I32", "37")]
    [InlineData("I64", "d6")]
    [InlineData("F32", "41")]
    [InlineData("F64", "47")]
    public void EqualityReadsTheMaskWithAnyTrue(string lane, string equal) =>
        Assert.Equal($"get 0,get 1,simd {equal},simd 53,set r",
            Run(new FixedSimdComparison(SimdComparison.Equal), "Lowered", true, lane));

    [Theory]
    [InlineData("LessThanAny", "39")]
    [InlineData("LessThanOrEqualAny", "3d")]
    [InlineData("GreaterThanAny", "3b")]
    [InlineData("GreaterThanOrEqualAny", "3f")]
    public void AMethodNameChoosesTheComparison(string name, string opcode) =>
        Assert.Equal($"get 0,get 1,simd {opcode},simd 53,set r", Run(new NamedSimdComparison(), name, true, "I32"));

    [Fact]
    public void AMethodThatIsNotAComparisonIsRejected() =>
        Assert.Throws<InvalidOperationException>(() => Run(new NamedSimdComparison(), "Sum", true, "I32"));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(new FixedSimdComparison(SimdComparison.Equal), "Lowered", false, "I32"));

    private static string Run(ISimdComparisonSelector comparison, string name, bool resolved, string lane) =>
        EmitNamed(name, guard => new SimdVectorAnyComparisonIntrinsicEmitter(guard, comparison),
            RuntimeIntrinsic.SimdCompareAny, 2, resolved, Lanes(Shape(lane)), Scalar(CliValueKind.I4));
}
