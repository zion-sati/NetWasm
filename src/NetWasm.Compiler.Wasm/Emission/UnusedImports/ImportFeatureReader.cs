// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Wasm.Emission.UnusedImports;

internal sealed class ImportFeatureReader : IImportFeatureReader
{
    // The runtime pack exports each feature's functions only for a module that lists the feature.
    private static readonly ImmutableDictionary<string, string> FeatureOfImport = ImmutableDictionary.CreateRange(
        StringComparer.Ordinal,
        [
            KeyValuePair.Create(RuntimeAbi.RuntimeHandleGet, NetWasmRuntimeFeatureIds.StrongHandles),
            KeyValuePair.Create(RuntimeAbi.RuntimeHandleNew, NetWasmRuntimeFeatureIds.StrongHandles),
            KeyValuePair.Create(RuntimeAbi.RuntimeFramesUnwind, NetWasmRuntimeFeatureIds.ValueFrames),
            KeyValuePair.Create(RuntimeAbi.RuntimeValueFrameEnter, NetWasmRuntimeFeatureIds.ValueFrames),
            KeyValuePair.Create(RuntimeAbi.RuntimeValueFrameEnterMapped, NetWasmRuntimeFeatureIds.ValueFrames),
            KeyValuePair.Create(RuntimeAbi.RuntimeValueFrameLeave, NetWasmRuntimeFeatureIds.ValueFrames),
            KeyValuePair.Create(RuntimeAbi.RuntimeValueFrameLeaveMapped, NetWasmRuntimeFeatureIds.ValueFrames),
        ]);

    public ImmutableArray<string?> Read(ImmutableArray<WasmFunctionImport> imports) =>
        [.. imports.Select(static import =>
            import.Module == RuntimeAbi.RuntimeModule ? FeatureOfImport.GetValueOrDefault(import.Name) : null)];
}
