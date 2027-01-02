// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Core.JavaScriptInterop;
using NetWasm.Compiler.Wasm.Emission.Planning;

namespace NetWasm.Compiler.Wasm.Emission.GeneratedFunctions;

internal sealed class AsyncJSImportSetAppender(
    IAsyncJSImportHelperAppender helpers,
    IJavaScriptImportNamer names) : IAsyncJSImportSetAppender
{
    private readonly IAsyncJSImportHelperAppender _helpers = helpers ?? throw new ArgumentNullException(nameof(helpers));
    private readonly IJavaScriptImportNamer _names = names ?? throw new ArgumentNullException(nameof(names));

    public void Append(IList<WasmFunctionDefinition> functions, int importCount,
        ImmutableDictionary<string, int>.Builder indices,
        WasmEmissionRequest request, IFunctionIndexResolver functionIndices,
        InteropImportPlan interopImports, IList<ManagedBoundaryPlanEntry> boundaryEntries)
    {
        ArgumentNullException.ThrowIfNull(functions);
        ArgumentOutOfRangeException.ThrowIfNegative(importCount);
        ArgumentNullException.ThrowIfNull(indices);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(functionIndices);
        ArgumentNullException.ThrowIfNull(boundaryEntries);

        var importNames = _names.Name(request.JSImportMethods);
        foreach (var binding in request.JavaScriptAsyncBindings.Values
                     .Where(binding => importNames.ContainsKey(binding.Method))
                     .OrderBy(binding => binding.Method.Assembly.Name,
                         StringComparer.Ordinal)
                     .ThenBy(binding => binding.Method.MetadataToken))
        {
            _helpers.Append(functions, importCount, indices, binding, importNames[binding.Method],
                functionIndices, interopImports, boundaryEntries);
        }
    }
}
