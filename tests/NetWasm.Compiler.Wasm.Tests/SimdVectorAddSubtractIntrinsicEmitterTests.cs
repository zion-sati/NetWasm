// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;
using static NetWasm.Compiler.Wasm.Tests.SimdLaneNumbers;

namespace NetWasm.Compiler.Wasm.Tests;

// Add and Subtract apply the second vector to the first with the lane's instruction.
public sealed class SimdVectorAddSubtractIntrinsicEmitterTests
{
    [Theory]
    [InlineData(false, "I8", "6e")]
    [InlineData(false, "I16", "8e")]
    [InlineData(false, "I32", "ae")]
    [InlineData(false, "I64", "ce")]
    [InlineData(false, "F32", "e4")]
    [InlineData(false, "F64", "f0")]
    [InlineData(true, "I8", "71")]
    [InlineData(true, "I16", "91")]
    [InlineData(true, "I32", "b1")]
    [InlineData(true, "I64", "d1")]
    [InlineData(true, "F32", "e5")]
    [InlineData(true, "F64", "f1")]
    public void TheLanesInstructionAppliesTheSecondVectorToTheFirst(bool subtract, string lane, string opcode) =>
        Assert.Equal($"get 0,get 1,simd {opcode},set 0",
            Run(subtract ? RuntimeIntrinsic.SimdSubtract : RuntimeIntrinsic.SimdAdd, true, lane));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(RuntimeIntrinsic.SimdAdd, false, "I32"));

    [Fact]
    public void AnOperationThatIsNotBinaryHasNoLowering()
    {
        var exception = Assert.Throws<InvalidOperationException>(() => Run(RuntimeIntrinsic.ArrayNativeLength, true, "I32"));

        Assert.Contains("has no lowering", exception.Message, StringComparison.Ordinal);
    }

    private static string Run(RuntimeIntrinsic intrinsic, bool resolved, string lane) =>
        Emit(guard => new SimdVectorAddSubtractIntrinsicEmitter(guard), intrinsic, 2, resolved, Lanes(Shape(lane)));
}
