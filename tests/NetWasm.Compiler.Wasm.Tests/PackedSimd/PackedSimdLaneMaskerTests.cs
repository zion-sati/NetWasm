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

public sealed class PackedSimdLaneMaskerTests
{
    [Theory]
    [InlineData(1, I8x16Splat, I8x16Equal)]
    [InlineData(2, I16x8Splat, I16x8Equal)]
    [InlineData(4, I32x4Splat, I32x4Equal)]
    public void TheMaskIsTheLaneNumbersEqualToTheIndex(int laneBytes, uint splat, uint equal)
    {
        var call = PackedSimdCall.Of(CliValueKind.V128, CliValueKind.V128, CliValueKind.I4);

        new PackedSimdLaneMasker().Mask(call.Lowering(laneBytes), call.Code, 1);

        Assert.Equal(
            [
                Const([.. Enumerable.Range(0, 16).Select(i => i % laneBytes == 0 ? (byte)(i / laneBytes) : (byte)0)]),
                "get a1", Simd(splat), Simd(equal),
            ],
            call.Emitted());
    }

    // The index is a 32-bit value, widened to compare with 64-bit lanes.
    [Fact]
    public void AnIndexIsWidenedToCompareWithSixtyFourBitLanes()
    {
        var call = PackedSimdCall.Of(CliValueKind.V128, CliValueKind.V128, CliValueKind.I4);

        new PackedSimdLaneMasker().Mask(call.Lowering(8), call.Code, 1);

        Assert.Equal(
            [
                Const(0, 0, 0, 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0, 0),
                "get a1", Op(WasmOpcodes.I64ExtendI32Unsigned), Simd(I64x2Splat), Simd(I64x2Equal),
            ],
            call.Emitted());
    }
}
