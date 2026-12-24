// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

// A page session calls exports in the same realm: synchronous exports return directly. An asynchronous export takes a
// trailing { signal }, as a worker call does.
internal sealed class PageJavaScriptExportDeclarer(IJavaScriptExportParameterNamer names) : IJavaScriptExportDeclarer
{
    private readonly IJavaScriptExportParameterNamer _names = names ?? throw new ArgumentNullException(nameof(names));

    public string Declare(WorkerJavaScriptExport export)
    {
        var result = JavaScriptExportTypes.TypeScriptType(export.Result, allowVoid: true, !export.NonNullableResult);
        return export.AsyncReturn is null
            ? $"{JavaScriptExportTypes.Signature(export, _names.Name(export), [])}: {result};"
            : $"{JavaScriptExportTypes.Signature(export, _names.Name(export), ["options?: NetWasmCallOptions"])}: "
                + $"Promise<{result}>;";
    }
}
