// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;

namespace NetWasm.Compiler.Wasm.Emission.Planning;

internal sealed class InteropImportPlanner(IInteropImportNeedsReader needs, IInteropImportPlacer placer) : IInteropImportPlanner
{
    private readonly IInteropImportNeedsReader _needs = needs ?? throw new ArgumentNullException(nameof(needs));
    private readonly IInteropImportPlacer _placer = placer ?? throw new ArgumentNullException(nameof(placer));

    public InteropImportPlan Build(WasmEmissionRequest request, int firstIndex)
    {
        ArgumentNullException.ThrowIfNull(request);
        var useJavaScriptExportBoundary =
            request.UseJavaScriptExportBoundary ||
            request.ModuleProfile == WasmModuleProfile.CoreApplication;
        return _placer.Place(_needs.Read(request, useJavaScriptExportBoundary), firstIndex) with
        {
            UseJavaScriptExportBoundary = useJavaScriptExportBoundary,
        };
    }
}
