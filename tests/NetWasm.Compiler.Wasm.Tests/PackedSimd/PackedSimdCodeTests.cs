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

public sealed class PackedSimdCodeTests
{
    [Fact]
    public void AnArgumentIsTheLocalOfItsStackSlotInItsStackKind()
    {
        var call = PackedSimdCall.Of(CliValueKind.V128, CliValueKind.V128, CliValueKind.I4);

        Assert.Equal(call.Request.Local(0, CliValueKind.V128), PackedSimdCode.Argument(call.Request, 0));
        Assert.Equal(call.Request.Local(1, CliValueKind.I4), PackedSimdCode.Argument(call.Request, 1));
    }

    [Fact]
    public void GetAndSetReadAndWriteALocal()
    {
        var call = PackedSimdCall.Of(CliValueKind.V128, CliValueKind.V128, CliValueKind.I4);

        PackedSimdCode.Get(call.Code, PackedSimdCode.Argument(call.Request, 1));
        PackedSimdCode.Set(call.Code, PackedSimdCode.Argument(call.Request, 0));

        Assert.Equal(["get a1", "set a0"], call.Emitted());
    }

    [Fact]
    public void SimdWritesItsSubopcode()
    {
        var call = PackedSimdCall.Of(CliValueKind.V128);

        PackedSimdCode.Simd(call.Code, I8x16Swizzle);

        Assert.Equal([Simd(I8x16Swizzle)], call.Emitted());
    }

    [Theory]
    [InlineData(1, false, I8x16Splat)]
    [InlineData(1, true, I8x16Splat)]
    [InlineData(2, false, I16x8Splat)]
    [InlineData(2, true, I16x8Splat)]
    [InlineData(4, false, I32x4Splat)]
    [InlineData(4, true, F32x4Splat)]
    [InlineData(8, false, I64x2Splat)]
    [InlineData(8, true, F64x2Splat)]
    public void ALaneIsSplatByItsWidthAndKind(int laneBytes, bool floating, uint expected) =>
        Assert.Equal(expected, PackedSimdCode.Splat(laneBytes, floating));

    [Theory]
    [InlineData(1, false, true, I8x16ExtractLaneSigned)]
    [InlineData(1, false, false, I8x16ExtractLaneUnsigned)]
    [InlineData(2, false, true, I16x8ExtractLaneSigned)]
    [InlineData(2, false, false, I16x8ExtractLaneUnsigned)]
    [InlineData(4, true, false, F32x4ExtractLane)]
    [InlineData(4, false, true, I32x4ExtractLane)]
    [InlineData(8, true, false, F64x2ExtractLane)]
    [InlineData(8, false, false, I64x2ExtractLane)]
    public void TheFirstLaneIsExtractedByItsWidthKindAndSign(int laneBytes, bool floating, bool signedLane, uint expected)
    {
        var call = PackedSimdCall.Of(CliValueKind.V128);

        PackedSimdCode.ExtractFirst(call.Code, laneBytes, floating, signedLane);

        Assert.Equal([Pair(expected)], call.Emitted());
    }

    [Theory]
    [InlineData(1, 0u)]
    [InlineData(2, 1u)]
    [InlineData(4, 2u)]
    [InlineData(8, 3u)]
    public void ALaneLoadsAsAnUnsignedIntegerOfItsWidth(int laneBytes, uint alignment)
    {
        var call = PackedSimdCall.Of(CliValueKind.V128);
        var opcode = laneBytes switch { 1 => WasmOpcodes.I32Load8Unsigned, 2 => WasmOpcodes.I32Load16Unsigned, 4 => WasmOpcodes.I32Load, _ => WasmOpcodes.I64Load };

        PackedSimdCode.Load(call.Code, laneBytes);

        Assert.Equal([Memory(opcode, alignment)], call.Emitted());
    }

    [Theory]
    [InlineData(1, 0u)]
    [InlineData(2, 1u)]
    [InlineData(4, 2u)]
    [InlineData(8, 3u)]
    public void ALaneStoresAsAnIntegerOfItsWidth(int laneBytes, uint alignment)
    {
        var call = PackedSimdCall.Of(CliValueKind.V128);
        var opcode = laneBytes switch { 1 => WasmOpcodes.I32Store8, 2 => WasmOpcodes.I32Store16, 4 => WasmOpcodes.I32Store, _ => WasmOpcodes.I64Store };

        PackedSimdCode.Store(call.Code, laneBytes);

        Assert.Equal([Memory(opcode, alignment)], call.Emitted());
    }
}
