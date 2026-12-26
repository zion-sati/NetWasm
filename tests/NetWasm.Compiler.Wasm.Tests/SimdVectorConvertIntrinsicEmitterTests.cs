// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;

namespace NetWasm.Compiler.Wasm.Tests;

// Convert between float and int lanes: the 32-bit ones are SIMD instructions; the 64-bit ones convert lane by lane.
// Floating values truncate toward zero and saturate, with NaN becoming 0, as ConvertToInt32 and the rest do.
public sealed class SimdVectorConvertIntrinsicEmitterTests
{
    [Theory]
    [InlineData(false, "get 0,simd f8,set 0")]
    [InlineData(true, "get 0,simd f9,set 0")]
    public void FloatsTruncateAndSaturateToInts(bool resultUnsigned, string expected) =>
        Assert.Equal(expected, Run(true, Lanes(SimdLaneShape.F32, false, SimdLaneShape.I32, resultUnsigned)));

    [Theory]
    [InlineData(false, "get 0,simd fa,set 0")]
    [InlineData(true, "get 0,simd fb,set 0")]
    public void IntsConvertToFloats(bool isUnsigned, string expected) =>
        Assert.Equal(expected, Run(true, Lanes(SimdLaneShape.I32, isUnsigned, SimdLaneShape.F32)));

    // f64.convert_i64_s (0xb9) or _u (0xba) of each i64 lane, in a vector built lane by lane.
    [Theory]
    [InlineData(false, "get 0,simd 1d 0,op b9,simd 14,get 0,simd 1d 1,op b9,simd 22 1,set 0")]
    [InlineData(true, "get 0,simd 1d 0,op ba,simd 14,get 0,simd 1d 1,op ba,simd 22 1,set 0")]
    public void SixtyFourBitIntsConvertLaneByLane(bool isUnsigned, string expected) =>
        Assert.Equal(expected, Run(true, Lanes(SimdLaneShape.I64, isUnsigned, SimdLaneShape.F64)));

    // i64.trunc_sat_f64_s (6) or _u (7) of each f64 lane, in a vector built lane by lane.
    [Theory]
    [InlineData(false, "get 0,simd 21 0,prefixed 6,simd 12,get 0,simd 21 1,prefixed 6,simd 1e 1,set 0")]
    [InlineData(true, "get 0,simd 21 0,prefixed 7,simd 12,get 0,simd 21 1,prefixed 7,simd 1e 1,set 0")]
    public void SixtyFourBitFloatsTruncateLaneByLane(bool resultUnsigned, string expected) =>
        Assert.Equal(expected, Run(true, Lanes(SimdLaneShape.F64, false, SimdLaneShape.I64, resultUnsigned)));

    [Fact]
    public void APairWithNoConversionHasNoLowering()
    {
        var exception = Assert.Throws<InvalidOperationException>(() =>
            Run(true, Lanes(SimdLaneShape.I8, false, SimdLaneShape.I8)));

        Assert.Contains("has no lowering", exception.Message, StringComparison.Ordinal);
    }

    // The Native conversions leave NaN and overflow to the hardware; the others saturate on every engine.
    [Theory]
    [InlineData("ConvertToInt32Native", false, "101")]
    [InlineData("ConvertToUInt32Native", true, "102")]
    [InlineData("ConvertToInt32", false, "f8")]
    [InlineData("ConvertToUInt32", true, "f9")]
    public void RelaxedSimdConvertsOnlyWhatTheNativeMethodsLeaveToTheHardware(string name, bool resultUnsigned, string opcode) =>
        Assert.Equal($"get 0,simd {opcode},set 0", EmitRelaxed(name, guard => new SimdVectorConvertIntrinsicEmitter(guard),
            RuntimeIntrinsic.SimdConvert, 1, true, Lanes(SimdLaneShape.F32, false, SimdLaneShape.I32, resultUnsigned)));

    [Fact]
    public void TheNativeConversionsSaturateWithoutRelaxedSimd() =>
        Assert.Equal("get 0,simd f8,set 0", EmitNamed("ConvertToInt32Native", guard => new SimdVectorConvertIntrinsicEmitter(guard),
            RuntimeIntrinsic.SimdConvert, 1, true, Lanes(SimdLaneShape.F32, false, SimdLaneShape.I32), null));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(false, Lanes(SimdLaneShape.F32, false, SimdLaneShape.I32)));

    private static string Run(bool resolved, SimdVectorLanes lanes) => Emit(guard => new SimdVectorConvertIntrinsicEmitter(guard),
        RuntimeIntrinsic.SimdConvert, 1, resolved, lanes);
}
