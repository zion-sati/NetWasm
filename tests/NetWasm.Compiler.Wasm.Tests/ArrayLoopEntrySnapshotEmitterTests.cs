// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Arrays;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Tests;

using static EmitterTestSupport;

public sealed class ArrayLoopEntrySnapshotEmitterTests
{
    private readonly RecordingSnapshots _snapshots = new();

    [Fact]
    public void ALoopTakesTheSnapshotsThePlanNamesForItInOrder()
    {
        var first = new ArrayReferenceSlot(false, 0);
        var second = new ArrayReferenceSlot(true, 1);
        var context = CreateMethodEmissionContext() with
        {
            ArrayMetadata = new(new ArrayMetadataCachingPlan([first, second], [])
            {
                LoopEntries = ImmutableDictionary<StructuredBlockId, ImmutableArray<ArrayReferenceSlot>>.Empty
                    .Add(new(7), [second, first]),
            }, []),
        };
        var emitter = new ArrayLoopEntrySnapshotEmitter(_snapshots);

        emitter.Emit(new RecordingInstructionWriter(), context, new StructuredBlockId(8));
        Assert.Empty(_snapshots.Slots);

        emitter.Emit(new RecordingInstructionWriter(), context, new StructuredBlockId(7));
        Assert.Equal([second, first], _snapshots.Slots);
    }

    [Fact]
    public void RejectsMissingDependenciesAndInput()
    {
        var emitter = new ArrayLoopEntrySnapshotEmitter(_snapshots);

        Assert.Throws<ArgumentNullException>(() => new ArrayLoopEntrySnapshotEmitter(null!));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(null!, CreateMethodEmissionContext(), new(0)));
        Assert.Throws<ArgumentNullException>(() => emitter.Emit(new RecordingInstructionWriter(), null!, new(0)));
    }

    private sealed class RecordingSnapshots : IArrayMetadataSnapshotEmitter
    {
        public List<ArrayReferenceSlot> Slots { get; } = [];

        public void Emit(IWasmInstructionWriter code, MethodEmissionContext context) => throw new InvalidOperationException();

        public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, ArrayReferenceSlot slot) => Slots.Add(slot);
    }
}
