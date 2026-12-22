// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;

namespace NetWasm.Compiler.Wasm.Tests;

// Store: v128.store of the vector to an address; with an element offset the address is advanced as Load's is.
public sealed class SimdVectorStoreIntrinsicEmitterTests
{
    [Theory]
    [InlineData("I16")]
    [InlineData("F32")]
    public void AnAddressIsStoredToAsItIs(string lane) =>
        Assert.Equal("get 1,get 0,simd b 0 0", Run(false, true, lane, 2));

    [Theory]
    [InlineData("I8", "1")]
    [InlineData("I16", "2")]
    [InlineData("I32", "4")]
    [InlineData("I64", "8")]
    [InlineData("F32", "4")]
    [InlineData("F64", "8")]
    public void AnOffsetOnWasm32IsScaledByTheLaneSizeInInts(string lane, string size) =>
        Assert.Equal($"get 1,get 2,op 41 {size},op 6c,op 6a,get 0,simd b 0 0", Run(false, true, lane, 3));

    [Theory]
    [InlineData("I8", "1")]
    [InlineData("I32", "4")]
    [InlineData("F64", "8")]
    public void AnOffsetOnWasm64IsScaledByTheLaneSizeInLongs(string lane, string size) =>
        Assert.Equal($"get 1,get 2,op 42 {size},op 7e,op 7c,get 0,simd b 0 0", Run(true, true, lane, 3));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(false, false, "I32", 3));

    // The vector is the first argument; the address and the offset are native integers.
    private static string Run(bool wide, bool resolved, string lane, int arguments) =>
        EmitOn(wide ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32, "Lowered",
            guard => new SimdVectorStoreIntrinsicEmitter(guard), RuntimeIntrinsic.SimdStore, arguments, resolved,
            Lanes(Shape(lane)), null, [null, .. Enumerable.Repeat<CliTypeIdentity?>(Scalar(CliValueKind.NativeInt), arguments - 1)]);
}
