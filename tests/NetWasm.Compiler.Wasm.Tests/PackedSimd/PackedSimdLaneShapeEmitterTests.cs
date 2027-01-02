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

public sealed class PackedSimdLaneShapeEmitterTests
{
    private readonly RecordingLanes _lanes = new();

    [Theory]
    [InlineData(1, false, true, I8x16ExtractLaneSigned)]
    [InlineData(1, false, false, I8x16ExtractLaneUnsigned)]
    [InlineData(4, true, false, F32x4ExtractLane)]
    [InlineData(8, false, false, I64x2ExtractLane)]
    public void ExtractingALaneChecksTheIndexSelectsTheLaneAndTakesItsFirst(int laneBytes, bool floating, bool signedLane, uint extract)
    {
        var call = PackedSimdCall.Of(CliValueKind.I4, CliValueKind.V128, CliValueKind.I4);

        new PackedSimdExtractLaneEmitter(_lanes, _lanes).Emit(
            call.Lowering(laneBytes, shape: PackedSimdShape.ExtractLane, floating: floating, signedLane: signedLane), call.Code);

        Assert.Equal(["check 1", "select 0 1"], _lanes.Asked);
        Assert.Equal([Op(WasmOpcodes.Select), Op(WasmOpcodes.Unreachable), Pair(extract)], call.Emitted());
    }

    [Theory]
    [InlineData(1, false, I8x16Splat)]
    [InlineData(4, false, I32x4Splat)]
    [InlineData(4, true, F32x4Splat)]
    [InlineData(8, true, F64x2Splat)]
    public void ReplacingALaneSplatsTheValueAndSelectsItIntoTheVectorByMask(int laneBytes, bool floating, uint splat)
    {
        var call = PackedSimdCall.Of(CliValueKind.V128, CliValueKind.V128, CliValueKind.I4, CliValueKind.I4);

        new PackedSimdReplaceLaneEmitter(_lanes, _lanes).Emit(
            call.Lowering(laneBytes, shape: PackedSimdShape.ReplaceLane, floating: floating), call.Code);

        Assert.Equal(["check 1", "mask 1"], _lanes.Asked);
        Assert.Equal(
            [Op(WasmOpcodes.Select), "get a2", Simd(splat), "get a0", Op(WasmOpcodes.Drop), Simd(V128BitSelect)],
            call.Emitted());
    }

    [Theory]
    [InlineData(1, false, 0u, I8x16Splat)]
    [InlineData(2, false, 1u, I16x8Splat)]
    [InlineData(4, true, 2u, I32x4Splat)]
    [InlineData(8, false, 3u, I64x2Splat)]
    public void LoadingALaneLoadsItAsIntegerBitsSplatsItAndSelectsItByMask(int laneBytes, bool floating, uint alignment, uint splat)
    {
        var call = PackedSimdCall.Of(CliValueKind.V128, CliValueKind.I4, CliValueKind.V128, CliValueKind.I4);
        var load = laneBytes switch { 1 => WasmOpcodes.I32Load8Unsigned, 2 => WasmOpcodes.I32Load16Unsigned, 4 => WasmOpcodes.I32Load, _ => WasmOpcodes.I64Load };

        new PackedSimdLoadLaneEmitter(_lanes, _lanes).Emit(
            call.Lowering(laneBytes, shape: PackedSimdShape.LoadLane, floating: floating), call.Code);

        Assert.Equal(["check 2", "mask 2"], _lanes.Asked);
        Assert.Equal(
            [Op(WasmOpcodes.Select), "get a0", Memory(load, alignment), Simd(splat), "get a1", Op(WasmOpcodes.Drop), Simd(V128BitSelect)],
            call.Emitted());
    }

    [Theory]
    [InlineData(1, 0u, I8x16ExtractLaneUnsigned)]
    [InlineData(2, 1u, I16x8ExtractLaneUnsigned)]
    [InlineData(4, 2u, I32x4ExtractLane)]
    [InlineData(8, 3u, I64x2ExtractLane)]
    public void StoringALaneSelectsItAndStoresItsFirstBitsAsAnInteger(int laneBytes, uint alignment, uint extract)
    {
        var call = PackedSimdCall.Of(CliValueKind.Void, CliValueKind.I4, CliValueKind.V128, CliValueKind.I4);
        var store = laneBytes switch { 1 => WasmOpcodes.I32Store8, 2 => WasmOpcodes.I32Store16, 4 => WasmOpcodes.I32Store, _ => WasmOpcodes.I64Store };

        new PackedSimdStoreLaneEmitter(_lanes, _lanes).Emit(
            call.Lowering(laneBytes, shape: PackedSimdShape.StoreLane, floating: true, signedLane: true), call.Code);

        Assert.Equal(["check 2", "select 1 2"], _lanes.Asked);
        Assert.Equal(
            [Op(WasmOpcodes.Select), "get a0", Op(WasmOpcodes.Unreachable), Pair(extract), Memory(store, alignment)],
            call.Emitted());
    }

    // The second swizzle reads the indices less 16, so the first vector's lanes wrap to 240 and above and select nothing.
    [Fact]
    public void AShuffleChecksItsIndicesThenJoinsTwoSwizzles()
    {
        var call = PackedSimdCall.Of(CliValueKind.V128, CliValueKind.V128, CliValueKind.V128, CliValueKind.V128);

        new PackedSimdShuffleEmitter(_lanes).Emit(call.Lowering(shape: PackedSimdShape.Shuffle), call.Code);

        Assert.Equal(["check indices 2"], _lanes.Asked);
        Assert.Equal(
            [
                Op(WasmOpcodes.Select), "get a0", "get a2", Simd(I8x16Swizzle), "get a1", "get a2", Const(Enumerable.Repeat((byte)16, 16).ToArray()),
                Simd(I8x16Subtract), Simd(I8x16Swizzle), Simd(V128Or),
            ],
            call.Emitted());
    }

    [Fact]
    public void RejectsMissingCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new PackedSimdExtractLaneEmitter(null!, _lanes));
        Assert.Throws<ArgumentNullException>(() => new PackedSimdExtractLaneEmitter(_lanes, null!));
        Assert.Throws<ArgumentNullException>(() => new PackedSimdReplaceLaneEmitter(null!, _lanes));
        Assert.Throws<ArgumentNullException>(() => new PackedSimdReplaceLaneEmitter(_lanes, null!));
        Assert.Throws<ArgumentNullException>(() => new PackedSimdLoadLaneEmitter(null!, _lanes));
        Assert.Throws<ArgumentNullException>(() => new PackedSimdLoadLaneEmitter(_lanes, null!));
        Assert.Throws<ArgumentNullException>(() => new PackedSimdStoreLaneEmitter(null!, _lanes));
        Assert.Throws<ArgumentNullException>(() => new PackedSimdStoreLaneEmitter(_lanes, null!));
        Assert.Throws<ArgumentNullException>(() => new PackedSimdShuffleEmitter(null!));
    }
}
