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

// An access reads the snapshot locals its method's loops keep for the array, when it has them, and the shape in memory otherwise.
public sealed class RectangularShapeReaderTests
{
    private static readonly ArrayReferenceSlot Slot = new(true, 0);
    private static readonly RectangularArraySnapshotLocals Snapshot = new([new(30, 31), new(32, 33)], 34);

    private readonly RecordingLayoutProvider _layouts = new();

    [Fact]
    public void ReadsTheSnapshotTheLoopsKeepForTheAccess()
    {
        var request = Request(context: Metadata(access: true, snapshot: true));

        var access = new RectangularShapeReader(_layouts).Read(Site(request));

        Assert.Equal(_layouts.Provide(), access.Shape);
        Assert.Same(Snapshot, access.Snapshot);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    [InlineData(false, false)]
    public void ReadsTheShapeWhenTheAccessHasNoSnapshot(bool access, bool snapshot)
    {
        var request = Request(context: Metadata(access, snapshot));

        var read = new RectangularShapeReader(_layouts).Read(Site(request));

        Assert.Equal(_layouts.Provide(), read.Shape);
        Assert.Null(read.Snapshot);
    }

    [Fact]
    public void RequiresTheLayoutProvider() =>
        Assert.Throws<ArgumentNullException>(() => new RectangularShapeReader(null!));

    // Offset 0, the request's instruction, is a planned access of the slot when access is set; the slot has a snapshot when snapshot is set.
    private static MethodEmissionContext Metadata(bool access, bool snapshot) => CreateMethodEmissionContext() with
    {
        ArrayMetadata = new(
            new ArrayMetadataCachingPlan([Slot], access ? ImmutableDictionary<int, ArrayReferenceSlot>.Empty.Add(0, Slot) : []),
            [])
        {
            RectangularSlots = snapshot
                ? ImmutableDictionary<ArrayReferenceSlot, RectangularArraySnapshotLocals>.Empty.Add(Slot, Snapshot)
                : [],
        },
    };
}
