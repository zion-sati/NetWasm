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

// Elements are stored row-major: the offset is (...(i0 * length1 + i1) * length2 + ...) + i(rank - 1).
public sealed class RowMajorOffsetEmitterTests
{
    private readonly MarkingLengths _lengths = new(6000);

    [Fact]
    public void TheFirstDimensionStartsTheOffsetWithItsIndex()
    {
        var writer = new RecordingInstructionWriter();

        new RowMajorOffsetEmitter(_lengths).Emit(Site(Request()), Access(), 20, 11, 0, writer);

        Assert.Equal([Get(11), Set(20)], Written(writer));
        Assert.Empty(_lengths.Dimensions);
    }

    [Fact]
    public void ALaterDimensionMultipliesTheOffsetByItsLengthAndAddsItsIndex()
    {
        var writer = new RecordingInstructionWriter();

        new RowMajorOffsetEmitter(_lengths).Emit(Site(Request()), Access(), 20, 12, 1, writer);

        Assert.Equal(
            [Get(20), I32(6001), Op(WasmOpcodes.I32Multiply), Get(12), Op(WasmOpcodes.I32Add), Set(20)],
            Written(writer));
        Assert.Equal([1], _lengths.Dimensions);
    }

    [Fact]
    public void RequiresTheLengthEmitter() =>
        Assert.Throws<ArgumentNullException>(() => new RowMajorOffsetEmitter(null!));

    private static RectangularShapeAccess Access() => new(new RecordingLayoutProvider().Provide(), null);
}
