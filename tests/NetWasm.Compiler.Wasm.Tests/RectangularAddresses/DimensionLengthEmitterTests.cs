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

// A dimension's length is read from the snapshot locals when the method keeps them, else from the shape in memory.
public sealed class DimensionLengthEmitterTests
{
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ReadsTheLengthFromTheShapeInMemory(bool memory64)
    {
        var layouts = new RecordingLayoutProvider(memory64 ? WasmTargetLayout.Wasm64 : WasmTargetLayout.Wasm32);
        var shape = layouts.Provide();
        var request = Request();
        var writer = new RecordingInstructionWriter();

        new DimensionLengthEmitter(layouts).Emit(Site(request), new(shape, null), 1, writer);

        Assert.Equal(
            [
                Get(10),
                memory64 ? Memory(WasmOpcodes.I64Load, 3, shape.ShapePointerOffset) : Memory(WasmOpcodes.I32Load, 2, shape.ShapePointerOffset),
                Memory(WasmOpcodes.I32Load, 2, shape.DimensionSize + shape.DimensionLengthOffset),
            ],
            Written(writer));
    }

    [Theory]
    [InlineData(0, 31)]
    [InlineData(1, 33)]
    public void ReadsTheLengthFromTheSnapshot(int dimension, int local)
    {
        var layouts = new RecordingLayoutProvider();
        var writer = new RecordingInstructionWriter();
        var snapshot = new RectangularArraySnapshotLocals([new(30, 31), new(32, 33)], 34);

        new DimensionLengthEmitter(layouts).Emit(Site(Request()), new(layouts.Provide(), snapshot), dimension, writer);

        Assert.Equal([Get(local)], Written(writer));
    }

    [Fact]
    public void RequiresTheTargetLayout() =>
        Assert.Throws<ArgumentNullException>(() => new DimensionLengthEmitter(null!));
}
