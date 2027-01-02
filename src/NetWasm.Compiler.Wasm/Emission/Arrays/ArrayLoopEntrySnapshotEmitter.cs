// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Structured;
using NetWasm.Compiler.Wasm.Emission.Methods;
using NetWasm.Compiler.Wasm.Encoding;

namespace NetWasm.Compiler.Wasm.Emission.Arrays;

internal sealed class ArrayLoopEntrySnapshotEmitter(
    IArrayMetadataSnapshotEmitter snapshots) : IArrayLoopEntrySnapshotEmitter
{
    private readonly IArrayMetadataSnapshotEmitter _snapshots =
        snapshots ?? throw new ArgumentNullException(nameof(snapshots));

    public void Emit(IWasmInstructionWriter code, MethodEmissionContext context, StructuredBlockId loopCondition)
    {
        ArgumentNullException.ThrowIfNull(code);
        ArgumentNullException.ThrowIfNull(context);
        if (!context.ArrayMetadata.Plan.LoopEntries.TryGetValue(loopCondition, out var slots))
        {
            return;
        }
        foreach (var slot in slots)
        {
            _snapshots.Emit(code, context, slot);
        }
    }
}
