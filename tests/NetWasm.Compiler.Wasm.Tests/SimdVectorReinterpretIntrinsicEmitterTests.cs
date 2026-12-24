// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.SimdVectors;
using static NetWasm.Compiler.Wasm.Tests.SimdEmitterRuns;

namespace NetWasm.Compiler.Wasm.Tests;

// Reinterpret is the same bits: the vector read and written back, whatever the lanes.
public sealed class SimdVectorReinterpretIntrinsicEmitterTests
{
    [Fact]
    public void TheVectorIsTheSameBits() =>
        Assert.Equal("get 0,set 0", Run(resolved: true));

    [Fact]
    public void AnElementTypeTheVectorsDoNotSupportEmitsNothing() =>
        Assert.Equal("", Run(resolved: false));

    private static string Run(bool resolved) => Emit(lanes => new SimdVectorReinterpretIntrinsicEmitter(lanes),
        RuntimeIntrinsic.SimdReinterpret, 1, resolved, Lanes(SimdLaneShape.I32));
}
