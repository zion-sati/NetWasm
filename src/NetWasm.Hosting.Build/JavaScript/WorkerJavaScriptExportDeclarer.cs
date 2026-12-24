// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

// A worker client posts every call, so each export returns a promise and takes call options.
internal sealed class WorkerJavaScriptExportDeclarer(IJavaScriptExportParameterNamer names) : IJavaScriptExportDeclarer
{
    private readonly IJavaScriptExportParameterNamer _names = names ?? throw new ArgumentNullException(nameof(names));

    public string Declare(WorkerJavaScriptExport export) =>
        $"{JavaScriptExportTypes.Signature(export, _names.Name(export), ["options?: NetWasmWorkerCallOptions"])}: "
        + $"Promise<{JavaScriptExportTypes.TypeScriptType(export.Result, allowVoid: true, !export.NonNullableResult)}>;";
}
