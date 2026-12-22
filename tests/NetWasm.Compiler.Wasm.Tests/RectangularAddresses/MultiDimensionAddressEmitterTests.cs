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

// An element's address of rank two or more: each dimension's index normalized, checked and folded into the row-major offset,
// then the data and the scaled offset.
public sealed class MultiDimensionAddressEmitterTests
{
    private readonly RecordingLayoutProvider _layouts = new();
    private readonly FakeLocals _locals = new();
    private readonly MarkingDimensionEmitter _normalizer = new(7100);
    private readonly MarkingDimensionEmitter _bounds = new(7200);
    private readonly MarkingRowMajor _rowMajor = new(7300);
    private readonly MarkingData _data = new(7001);
    private readonly FakeSizes _sizes = new(4);
    private readonly MarkingOffsets _offsets = new(7003);

    [Fact]
    public void FoldsEveryDimensionThenAddsTheScaledOffsetToTheData()
    {
        var request = Request(rank: 2);
        var access = new RectangularShapeAccess(_layouts.Provide(), null);
        var shapes = new FakeShapes(access);

        Emitter(shapes).Emit(Site(request), GetCodeWriter(request));

        Assert.Equal(
            [I32(7100), I32(7200), I32(7300), I32(7101), I32(7201), I32(7301), I32(7001), I32(7003)],
            Written(request));
        Assert.Single(shapes.Sites);
        Assert.Equal([(1, CliValueKind.I4), (2, CliValueKind.I4)], _locals.Reads);
        Assert.Equal([(101, 0), (102, 1)], _normalizer.Emitted);
        Assert.Equal([(101, 0), (102, 1)], _bounds.Emitted);
        var accumulator = request.Context.NumericTemporaryI4;
        Assert.Equal([(accumulator, 101, 0), (accumulator, 102, 1)], _rowMajor.Emitted);
        Assert.Equal([10], _data.ArrayLocals);
        Assert.Equal([Int32Type], _sizes.Reads);
        Assert.Equal([(accumulator, 4)], _offsets.Offsets);
    }

    [Fact]
    public void ReadsTheDataFromTheSnapshotWhenTheMethodKeepsOne()
    {
        var request = Request(rank: 2);
        var snapshot = new RectangularArraySnapshotLocals([new(30, 31), new(32, 33)], 34);
        var shapes = new FakeShapes(new RectangularShapeAccess(_layouts.Provide(), snapshot));

        Emitter(shapes).Emit(Site(request), GetCodeWriter(request));

        Assert.Equal(
            [I32(7100), I32(7200), I32(7300), I32(7101), I32(7201), I32(7301), Get(34), I32(7003)],
            Written(request));
        Assert.Empty(_data.ArrayLocals);
    }

    [Fact]
    public void FoldsEachDimensionOfAHigherRank()
    {
        var request = Request(rank: 3);
        var shapes = new FakeShapes(new RectangularShapeAccess(_layouts.Provide(), null));

        Emitter(shapes).Emit(Site(request), GetCodeWriter(request));

        Assert.Equal(3, _rowMajor.Emitted.Count);
        Assert.Equal([(101, 0), (102, 1), (103, 2)], _normalizer.Emitted);
    }

    [Fact]
    public void RequiresItsCollaborators()
    {
        var shapes = new FakeShapes(new RectangularShapeAccess(_layouts.Provide(), null));
        Assert.Throws<ArgumentNullException>(() => new MultiDimensionAddressEmitter(null!, _locals, _normalizer, _bounds, _rowMajor, _data, _sizes, _offsets));
        Assert.Throws<ArgumentNullException>(() => new MultiDimensionAddressEmitter(shapes, null!, _normalizer, _bounds, _rowMajor, _data, _sizes, _offsets));
        Assert.Throws<ArgumentNullException>(() => new MultiDimensionAddressEmitter(shapes, _locals, null!, _bounds, _rowMajor, _data, _sizes, _offsets));
        Assert.Throws<ArgumentNullException>(() => new MultiDimensionAddressEmitter(shapes, _locals, _normalizer, null!, _rowMajor, _data, _sizes, _offsets));
        Assert.Throws<ArgumentNullException>(() => new MultiDimensionAddressEmitter(shapes, _locals, _normalizer, _bounds, null!, _data, _sizes, _offsets));
        Assert.Throws<ArgumentNullException>(() => new MultiDimensionAddressEmitter(shapes, _locals, _normalizer, _bounds, _rowMajor, null!, _sizes, _offsets));
        Assert.Throws<ArgumentNullException>(() => new MultiDimensionAddressEmitter(shapes, _locals, _normalizer, _bounds, _rowMajor, _data, null!, _offsets));
        Assert.Throws<ArgumentNullException>(() => new MultiDimensionAddressEmitter(shapes, _locals, _normalizer, _bounds, _rowMajor, _data, _sizes, null!));
    }

    private MultiDimensionAddressEmitter Emitter(IRectangularShapeReader shapes) =>
        new(shapes, _locals, _normalizer, _bounds, _rowMajor, _data, _sizes, _offsets);
}
