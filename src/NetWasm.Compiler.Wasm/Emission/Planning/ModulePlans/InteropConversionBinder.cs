// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;

namespace NetWasm.Compiler.Wasm.Emission.Planning.ModulePlans;

internal sealed class InteropConversionBinder : IInteropConversionBinder
{
    public InteropImportPlan Bind(InteropImportPlan interop, WasmEmissionRequest request, FunctionIndexMap indices)
    {
        ArgumentNullException.ThrowIfNull(interop);
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(indices);
        var bound = interop with { RequiresExportFailure = request.ProducesJavaScriptErrors };
        return request.JavaScriptConversions.IsEmpty
            ? bound
            : bound with
            {
                Conversions = request.JavaScriptConversions.ToImmutableDictionary(
                    static conversion => conversion.Key,
                    conversion => indices.DirectMethods[conversion.Value.Definition.Key].Value,
                    StringComparer.Ordinal),
            };
    }
}
