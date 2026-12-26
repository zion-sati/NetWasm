// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Instructions;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects;
using NetWasm.Compiler.Wasm.Emission.Instructions.Objects.RectangularAddresses;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Emission.Planning;
using NetWasm.Compiler.Wasm.Emission.Support;
using NetWasm.Compiler.Wasm.Encoding;
using static NetWasm.Compiler.Wasm.Tests.EmitterTestSupport;
using static NetWasm.Compiler.Wasm.Tests.RectangularAddresses.RectangularAddressFixtures;

namespace NetWasm.Compiler.Wasm.Tests.RectangularAddresses;

// An index is normalized by subtracting its dimension's lower bound, from the snapshot locals or the shape in memory.
public sealed class DimensionIndexNormalizerTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void SubtractsTheLowerBoundTheShapeHolds(bool memory64)
    {
        var layouts = new RecordingLayoutProvider(memory64 ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32);
        var shape = layouts.Provide();
        var writer = new RecordingInstructionWriter();

        new DimensionIndexNormalizer(layouts).Emit(Site(Request(rank: 2)), new(shape, null), 11, 1, writer);

        Assert.Equal(
            [
                Get(11),
                Get(10),
                memory64 ? Memory(WasmOpcodes.I64Load, 3, shape.ShapePointerOffset) : Memory(WasmOpcodes.I32Load, 2, shape.ShapePointerOffset),
                Memory(WasmOpcodes.I32Load, 2, shape.LowerBoundOffset(2, 1)),
                Op(WasmOpcodes.I32Subtract),
                Set(11),
            ],
            Written(writer));
    }

    [Fact]
    public void SubtractsTheLowerBoundTheSnapshotHolds()
    {
        var layouts = new RecordingLayoutProvider();
        var writer = new RecordingInstructionWriter();
        var snapshot = new RectangularArraySnapshotLocals([new(30, 31), new(32, 33)], 34);

        new DimensionIndexNormalizer(layouts).Emit(Site(Request(rank: 2)), new(layouts.Provide(), snapshot), 11, 1, writer);

        Assert.Equal([Get(11), Get(32), Op(WasmOpcodes.I32Subtract), Set(11)], Written(writer));
    }

    // No array of the program has lower bounds: the index is the offset in its dimension.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void AProgramWithoutLowerBoundsSubtractsNone(bool cached)
    {
        var layouts = new RecordingLayoutProvider();
        var writer = new RecordingInstructionWriter();
        var request = Request(rank: 2);
        request = request with { Context = request.Context with { CreatesBoundedArrays = false } };

        new DimensionIndexNormalizer(layouts).Emit(Site(request),
            new(layouts.Provide(), cached ? new([new(30, 31), new(32, 33)], 34) : null), 11, 1, writer);

        Assert.Empty(Written(writer));
    }

    [Fact]
    public void RequiresTheTargetLayout() =>
        Assert.Throws<ArgumentNullException>(() => new DimensionIndexNormalizer(null!));
}
