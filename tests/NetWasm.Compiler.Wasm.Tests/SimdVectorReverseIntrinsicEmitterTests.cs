// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;

namespace NetWasm.Compiler.Wasm.Tests;

// Reverse puts the lanes of a vector in the opposite order.
public sealed class SimdVectorReverseIntrinsicEmitterTests
{
    // The bytes inside a lane keep their order. Engines have an instruction for exchanging the halves only.
    [Theory]
    [InlineData("I8", "get 0,simd bytes c f e d c b a 9 8 7 6 5 4 3 2 1 0,simd e")]
    [InlineData("I16", "get 0,simd bytes c e f c d a b 8 9 6 7 4 5 2 3 0 1,simd e")]
    [InlineData("I32", "get 0,simd bytes c c d e f 8 9 a b 4 5 6 7 0 1 2 3,simd e")]
    [InlineData("F64", "get 0,get 0,shuffle 8 9 10 11 12 13 14 15 16 17 18 19 20 21 22 23")]
    public void AVectorIsReversedByOneShuffle(string lane, string expected) => Assert.Equal($"{expected},set 0", Run(true, lane));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() => Assert.Equal("", Run(false, "I32"));

    private static string Run(bool resolved, string lane) =>
        Emit(guard => new SimdVectorReverseIntrinsicEmitter(guard), RuntimeIntrinsic.SimdReverse, 1, resolved, Lanes(Shape(lane)));
}
