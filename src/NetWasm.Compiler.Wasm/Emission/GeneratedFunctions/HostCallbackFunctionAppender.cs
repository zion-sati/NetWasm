// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class HostCallbackFunctionAppender(
    IHostCallbackFunctionEmitter callbacks,
    IHostCallbackFunctionTypeResolver functionTypes,
    IManagedBoundaryPlanBuilder boundaries) : IHostCallbackFunctionAppender
{
    public void Append(
        IList<WasmFunctionDefinition> functions,
        int importCount,
        IDictionary<string, int> indices,
        HostCallbackDeclaration callback,
        string exportName,
        FunctionIndexMap functionIndices,
        RuntimeInitializationPlan initialization,
        InteropImportPlan interopImports,
        RuntimeImportSelection runtimeImportSelection,
        ICollection<ManagedBoundaryPlanEntry> boundaryEntries)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentOutOfRangeException.ThrowIfNegative(importCount);
        ArgumentNullException.ThrowIfNull(indices);
        ArgumentNullException.ThrowIfNull(callback);
        ArgumentException.ThrowIfNullOrWhiteSpace(exportName);
        ArgumentNullException.ThrowIfNull(functionIndices);
        ArgumentNullException.ThrowIfNull(initialization);
        ArgumentNullException.ThrowIfNull(interopImports);
        ArgumentNullException.ThrowIfNull(boundaryEntries);

        var callbackIndex = importCount + functions.Count;
        indices.Add(exportName, callbackIndex);
        functions.Add(new WasmFunctionDefinition(
            exportName,
            functionTypes.Resolve(callback.Invoke),
            callbacks.Emit(
                callback,
                functionIndices,
                initialization,
                interopImports,
                runtimeImportSelection)));
        boundaryEntries.Add(boundaries.Build(new(
            [.. functions],
            importCount,
            callbackIndex,
            exportName,
            ManagedBoundaryKind.HostCallback,
            true)));
    }
}
