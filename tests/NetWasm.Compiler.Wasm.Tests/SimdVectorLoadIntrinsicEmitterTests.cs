// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;

namespace NetWasm.Compiler.Wasm.Tests;

// Load: v128.load from an address; with an element offset the address is advanced by the offset times the lane size, as an
// int on wasm32 and as a long on wasm64.
public sealed class SimdVectorLoadIntrinsicEmitterTests
{
    [Theory]
    [InlineData("I8")]
    [InlineData("F64")]
    public void AnAddressIsLoadedFromAsItIs(string lane) =>
        Assert.Equal("get 0,simd 0 0 0,set r", Run(false, true, lane, 1));

    [Theory]
    [InlineData("I8", "1")]
    [InlineData("I16", "2")]
    [InlineData("I32", "4")]
    [InlineData("I64", "8")]
    [InlineData("F32", "4")]
    [InlineData("F64", "8")]
    public void AnOffsetOnWasm32IsScaledByTheLaneSizeInInts(string lane, string size) =>
        Assert.Equal($"get 0,get 1,op 41 {size},op 6c,op 6a,simd 0 0 0,set r", Run(false, true, lane, 2));

    [Theory]
    [InlineData("I8", "1")]
    [InlineData("I32", "4")]
    [InlineData("F64", "8")]
    public void AnOffsetOnWasm64IsScaledByTheLaneSizeInLongs(string lane, string size) =>
        Assert.Equal($"get 0,get 1,op 42 {size},op 7e,op 7c,simd 0 0 0,set r", Run(true, true, lane, 2));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(false, false, "I32", 2));

    private static string Run(bool wide, bool resolved, string lane, int arguments) =>
        EmitOn(wide ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32, "Lowered",
            guard => new SimdVectorLoadIntrinsicEmitter(guard), RuntimeIntrinsic.SimdLoad, arguments, resolved,
            Lanes(Shape(lane)), null, Enumerable.Repeat<CliTypeIdentity?>(Scalar(CliValueKind.NativeInt), arguments).ToArray());
}
