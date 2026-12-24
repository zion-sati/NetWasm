// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

// Whether a comparison holds in every lane: the comparison's mask, then the lane width's all-true instruction.
public sealed class SimdVectorAllComparisonIntrinsicEmitterTests
{
    [Theory]
    [InlineData("I8", "23", "63")]
    [InlineData("I16", "2d", "83")]
    [InlineData("I32", "37", "a3")]
    [InlineData("I64", "d6", "c3")]
    [InlineData("F32", "41", "a3")]
    [InlineData("F64", "47", "c3")]
    public void EqualityReadsTheMaskWithTheLaneWidthsAllTrue(string lane, string equal, string allTrue) =>
        Assert.Equal($"get 0,get 1,simd {equal},simd {allTrue},set r",
            Run(new FixedSimdComparison(SimdComparison.Equal), "Lowered", true, lane));

    [Theory]
    [InlineData("LessThanAll", "39")]
    [InlineData("LessThanOrEqualAll", "3d")]
    [InlineData("GreaterThanAll", "3b")]
    [InlineData("GreaterThanOrEqualAll", "3f")]
    public void AMethodNameChoosesTheComparison(string name, string opcode) =>
        Assert.Equal($"get 0,get 1,simd {opcode},simd a3,set r", Run(new NamedSimdComparison(), name, true, "I32"));

    [Fact]
    public void AMethodThatIsNotAComparisonIsRejected()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Run(new NamedSimdComparison(), "Add", true, "I32"));

        Assert.Contains("'Add' is not a vector comparison", exception.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(new FixedSimdComparison(SimdComparison.Equal), "Lowered", false, "I32"));

    private static string Run(ISimdComparisonSelector comparison, string name, bool resolved, string lane) =>
        EmitNamed(name, guard => new SimdVectorAllComparisonIntrinsicEmitter(guard, comparison),
            RuntimeIntrinsic.SimdCompareAll, 2, resolved, Lanes(Shape(lane)), Scalar(CliValueKind.I4));
}
