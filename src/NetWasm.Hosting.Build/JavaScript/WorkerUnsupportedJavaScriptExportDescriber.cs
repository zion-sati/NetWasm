// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

// A page object cannot be posted to a worker, and a worker's object cannot be posted back.
internal sealed class WorkerUnsupportedJavaScriptExportDescriber : IUnsupportedJavaScriptExportDescriber
{
    public string? Describe(WorkerJavaScriptExport export) =>
        export.Parameters.Any(IsRealmBound) || IsRealmBound(export.Result)
            ? $"JavaScript export '{export.Name}' passes a JSObject, which cannot cross into a Web Worker. "
                + "Publish it with the page host (NetWasmJavaScriptHosts=page)."
            : null;

    private static bool IsRealmBound(string type) => type is "object" or "object[]";
}
