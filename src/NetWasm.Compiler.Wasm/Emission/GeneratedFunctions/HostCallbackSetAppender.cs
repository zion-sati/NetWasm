// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core.JavaScriptInterop;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class HostCallbackSetAppender(
    IHostCallbackFunctionAppender callbacks,
    IHostCallbackExportNamer names) : IHostCallbackSetAppender
{
    private readonly IHostCallbackFunctionAppender _callbacks = callbacks ?? throw new ArgumentNullException(nameof(callbacks));
    private readonly IHostCallbackExportNamer _names = names ?? throw new ArgumentNullException(nameof(names));

    public void Append(IList<WasmFunctionDefinition> functions, int importCount,
        IDictionary<string, int> callbackIndices,
        WasmEmissionRequest request,
        FunctionIndexMap functionIndices, RuntimeInitializationPlan initialization,
        InteropImportPlan interopImports,
        RuntimeImportSelection runtimeImportSelection,
        ICollection<ManagedBoundaryPlanEntry> boundaryEntries)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentOutOfRangeException.ThrowIfNegative(importCount);
        ArgumentNullException.ThrowIfNull(callbackIndices);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(functionIndices);
        ArgumentNullException.ThrowIfNull(initialization);
        ArgumentNullException.ThrowIfNull(interopImports);
        ArgumentNullException.ThrowIfNull(boundaryEntries);

        var exportNames = _names.Name(request.JSImportMethods, request.HostCallbacks);
        foreach (var (exportName, declaration) in request.HostCallbacks
                     .Select(callback => (ExportName: exportNames[(callback.ImportMethod, callback.ParameterIndex)], callback))
                     .OrderBy(named => named.ExportName, StringComparer.Ordinal))
        {
            _callbacks.Append(functions, importCount, callbackIndices, declaration, exportName,
                functionIndices, initialization, interopImports,
                runtimeImportSelection, boundaryEntries);
        }
    }
}
