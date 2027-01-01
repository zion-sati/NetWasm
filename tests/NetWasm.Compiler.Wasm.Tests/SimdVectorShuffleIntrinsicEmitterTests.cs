// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;

namespace NetWasm.Compiler.Wasm.Tests;

// Shuffle reads zero for an index past the last lane on every engine. ShuffleNative leaves that index to the hardware,
// so relaxed SIMD may take it.
public sealed class SimdVectorShuffleIntrinsicEmitterTests
{
    [Theory]
    [InlineData("Shuffle", false, "e")]
    [InlineData("ShuffleNative", false, "e")]
    [InlineData("Shuffle", true, "e")]
    [InlineData("ShuffleNative", true, "100")]
    public void OnlyShuffleNativeIsRelaxed(string name, bool relaxed, string opcode) =>
        Assert.Equal($"get 0,get 1,simd {opcode},set 0", Run(name, relaxed, SimdLaneShape.I8));

    // Wider lanes scale their indices to bytes the same way either way: the instruction that reads them is all that changes.
    [Theory]
    [InlineData("I16")]
    [InlineData("I32")]
    [InlineData("I64")]
    public void WiderLanesScaleTheirIndicesTheSameWay(string lane)
    {
        var exact = Run("ShuffleNative", false, Shape(lane));

        Assert.EndsWith(",simd e,set 0", exact, StringComparison.Ordinal);
        Assert.Equal(exact.Replace(",simd e,set 0", ",simd 100,set 0", StringComparison.Ordinal), Run("ShuffleNative", true, Shape(lane)));
    }

    // ZipLower, ConcatUpperLower and the rest take their lanes from two vectors in a fixed order, on every engine.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AFixedPermutationIsNeverRelaxed(bool relaxed)
    {
        Func<ISimdVectorLaneGuard, IRuntimeIntrinsicEmitter> emitter = guard => new SimdVectorPermutationIntrinsicEmitter(guard);

        var code = relaxed
            ? EmitRelaxed("ZipLower", emitter, RuntimeIntrinsic.SimdPermute, 2, true, Lanes(SimdLaneShape.I32))
            : EmitNamed("ZipLower", emitter, RuntimeIntrinsic.SimdPermute, 2, true, Lanes(SimdLaneShape.I32), null);

        Assert.Equal("get 0,get 1,shuffle 0 1 2 3 16 17 18 19 4 5 6 7 20 21 22 23,set 0", code);
    }

    [Fact]
    public void ALowerAndAnUpperHalfAreJoinedByOneShuffle() =>
        Assert.Equal("get 0,get 1,shuffle 0 1 2 3 4 5 6 7 24 25 26 27 28 29 30 31,set 0",
            EmitNamed("ConcatLowerUpper", guard => new SimdVectorPermutationIntrinsicEmitter(guard), RuntimeIntrinsic.SimdPermute, 2, true,
                Lanes(SimdLaneShape.I32), null));

    [Theory]
    [InlineData("Shuffle", RuntimeIntrinsic.SimdShuffle)]
    [InlineData("ZipLower", RuntimeIntrinsic.SimdPermute)]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing(string name, RuntimeIntrinsic intrinsic) =>
        Assert.Equal("", EmitNamed(name, guard => new SimdVectorPermutationIntrinsicEmitter(guard), intrinsic, 2, false, Lanes(SimdLaneShape.I32), null));

    private static string Run(string name, bool relaxed, SimdLaneShape lane) => relaxed
        ? EmitRelaxed(name, guard => new SimdVectorPermutationIntrinsicEmitter(guard), RuntimeIntrinsic.SimdShuffle, 2, true, Lanes(lane))
        : EmitNamed(name, guard => new SimdVectorPermutationIntrinsicEmitter(guard), RuntimeIntrinsic.SimdShuffle, 2, true, Lanes(lane), null);
}
