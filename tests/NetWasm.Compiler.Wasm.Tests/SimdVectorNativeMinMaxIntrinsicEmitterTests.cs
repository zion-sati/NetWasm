// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;

namespace NetWasm.Compiler.Wasm.Tests;

// MinNative and MaxNative: floating lanes take the pseudo-minimum with its operands swapped, which gives the right operand
// for a NaN and for two zeros, or the relaxed instruction, which leaves those to the engine. Integers are Min and Max.
public sealed class SimdVectorNativeMinMaxIntrinsicEmitterTests
{
    [Theory]
    [InlineData(false, "F32", "ea")]
    [InlineData(true, "F32", "eb")]
    [InlineData(false, "F64", "f6")]
    [InlineData(true, "F64", "f7")]
    public void FloatingLanesGiveTheRightOperandUnlessTheLeftIsLessOrGreater(bool maximum, string lane, string opcode) =>
        Assert.Equal($"get 1,get 0,simd {opcode},set 0", Run(false, maximum, true, lane));

    [Theory]
    [InlineData(false, "F32", "10d")]
    [InlineData(true, "F32", "10e")]
    [InlineData(false, "F64", "10f")]
    [InlineData(true, "F64", "110")]
    public void RelaxedSimdLeavesNaNAndSignedZerosToTheEngine(bool maximum, string lane, string opcode) =>
        Assert.Equal($"get 0,get 1,simd {opcode},set 0", Run(true, maximum, true, lane));

    [Theory]
    [InlineData(false, false, RuntimeIntrinsic.SimdMinimum)]
    [InlineData(true, false, RuntimeIntrinsic.SimdMaximum)]
    [InlineData(false, true, RuntimeIntrinsic.SimdMinimum)]
    [InlineData(true, true, RuntimeIntrinsic.SimdMaximum)]
    public void IntegerLanesAreMinAndMax(bool maximum, bool relaxed, RuntimeIntrinsic expected)
    {
        var integers = new RecordingEmitter();

        Assert.Equal("", Run(relaxed, maximum, true, "I32", integers));

        Assert.Equal([expected], integers.Intrinsics);
    }

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing()
    {
        var integers = new RecordingEmitter();

        Assert.Equal("", Run(false, false, false, "I32", integers));

        Assert.Empty(integers.Intrinsics);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>("lanes", () => new SimdVectorNativeMinMaxIntrinsicEmitter(null!, new RecordingEmitter()));
        Assert.Throws<ArgumentNullException>("integerMinMax", () => Run(false, false, true, "F32", null));
    }

    private static string Run(bool relaxed, bool maximum, bool resolved, string lane) =>
        Run(relaxed, maximum, resolved, lane, new RecordingEmitter());

    private static string Run(bool relaxed, bool maximum, bool resolved, string lane, IRuntimeIntrinsicEmitter? integers)
    {
        var intrinsic = maximum ? RuntimeIntrinsic.SimdMaximumNative : RuntimeIntrinsic.SimdMinimumNative;
        var name = maximum ? "MaxNative" : "MinNative";
        return relaxed
            ? EmitRelaxed(name, guard => new SimdVectorNativeMinMaxIntrinsicEmitter(guard, integers!), intrinsic, 2, resolved, Lanes(Shape(lane)))
            : EmitNamed(name, guard => new SimdVectorNativeMinMaxIntrinsicEmitter(guard, integers!), intrinsic, 2, resolved, Lanes(Shape(lane)), null);
    }

    private sealed class RecordingEmitter : IRuntimeIntrinsicEmitter
    {
        public List<RuntimeIntrinsic> Intrinsics { get; } = [];

        public void Emit(RuntimeIntrinsicEmissionRequest request, IWasmInstructionWriter code) => Intrinsics.Add(request.Intrinsic);
    }
}
