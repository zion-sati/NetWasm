// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Instructions.Calls;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime;
using NetWasm.Compiler.Wasm.Emission.Instructions.Runtime.PackedSimd;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.WasmSimdOpcodes;

namespace NetWasm.Compiler.Wasm.Tests.PackedSimd;

using static NetWasm.Compiler.Wasm.Tests.PackedSimd.PackedSimdWords;

public sealed class PackedSimdLaneSelectorTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(4)]
    [InlineData(8)]
    public void TheIndexedLanesBytesMoveToLaneZero(int laneBytes)
    {
        var call = PackedSimdCall.Of(CliValueKind.V128, CliValueKind.V128, CliValueKind.I4);

        new PackedSimdLaneSelector().Select(call.Lowering(laneBytes), call.Code, 0, 1);

        Assert.Equal(
            [
                "get a0", "get a1", $"i32 {laneBytes}", Op(WasmOpcodes.I32Multiply), Simd(I8x16Splat),
                Const([.. Enumerable.Range(0, 16).Select(i => (byte)(i % laneBytes))]), Simd(I8x16Add), Simd(I8x16Swizzle),
            ],
            call.Emitted());
    }

    [Fact]
    public void ReadsTheVectorAndTheIndexFromTheArgumentsItIsGiven()
    {
        var call = PackedSimdCall.Of(CliValueKind.V128, CliValueKind.I4, CliValueKind.I4, CliValueKind.I4, CliValueKind.V128);

        new PackedSimdLaneSelector().Select(call.Lowering(4), call.Code, 3, 2);

        Assert.Equal(["get a3", "get a2"], call.Emitted().Take(2));
    }
}
