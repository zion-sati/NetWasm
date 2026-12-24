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

// A rank one element's address: the index normalized by the runtime's lower bound, checked against the array's length, then
// the data pointer and the scaled index.
public sealed class RankOneAddressEmitterTests
{
    private readonly RecordingLayoutProvider _layouts = new();
    private readonly FakeLocals _locals = new();
    private readonly MarkingRankOneNormalizer _normalizer = new(7001);
    private readonly MarkingThrows _throws = new();
    private readonly MarkingData _data = new(7002);
    private readonly FakeSizes _sizes = new(4);
    private readonly MarkingOffsets _offsets = new(7003);

    [Fact]
    public void NormalizesChecksTheLengthAndAddsTheScaledIndexToTheData()
    {
        var request = Request(rank: 1);

        Emitter().Emit(Site(request), GetCodeWriter(request));

        Assert.Equal(
            [
                I32(7001),
                Get(101),
                Get(10),
                Memory(WasmOpcodes.I32Load, 2, _layouts.ArrayLengthOffset),
                Op(WasmOpcodes.I32GreaterThanOrEqualUnsigned),
                Throw(ManagedExceptionKind.IndexOutOfRange),
                I32(7002),
                I32(7003),
            ],
            Written(request));
        Assert.Equal([(1, CliValueKind.I4)], _locals.Reads);
        Assert.Equal([(10, 101)], _normalizer.Normalized);
        Assert.Equal([(ManagedExceptionKind.IndexOutOfRange, OptionalFunctionIndex.At(7))], _throws.Thrown);
        Assert.Equal([10], _data.ArrayLocals);
        Assert.Equal([Int32Type], _sizes.Reads);
        Assert.Equal([(101, 4)], _offsets.Offsets);
    }

    [Fact]
    public void ReadsTheIndexFromTheSlotAfterTheArray()
    {
        var request = Request(rank: 1);

        Emitter().Emit(Site(request, arraySlot: 3), GetCodeWriter(request));

        Assert.Equal([(4, CliValueKind.I4)], _locals.Reads);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        Assert.Throws<ArgumentNullException>(() => new RankOneAddressEmitter(null!, _normalizer, _layouts, _throws, _data, _sizes, _offsets));
        Assert.Throws<ArgumentNullException>(() => new RankOneAddressEmitter(_locals, null!, _layouts, _throws, _data, _sizes, _offsets));
        Assert.Throws<ArgumentNullException>(() => new RankOneAddressEmitter(_locals, _normalizer, null!, _throws, _data, _sizes, _offsets));
        Assert.Throws<ArgumentNullException>(() => new RankOneAddressEmitter(_locals, _normalizer, _layouts, null!, _data, _sizes, _offsets));
        Assert.Throws<ArgumentNullException>(() => new RankOneAddressEmitter(_locals, _normalizer, _layouts, _throws, null!, _sizes, _offsets));
        Assert.Throws<ArgumentNullException>(() => new RankOneAddressEmitter(_locals, _normalizer, _layouts, _throws, _data, null!, _offsets));
        Assert.Throws<ArgumentNullException>(() => new RankOneAddressEmitter(_locals, _normalizer, _layouts, _throws, _data, _sizes, null!));
    }

    private RankOneAddressEmitter Emitter() => new(_locals, _normalizer, _layouts, _throws, _data, _sizes, _offsets);
}
