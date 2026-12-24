// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface IJavaScriptExportDeclarer
{
    /// <summary>The TypeScript member that declares <paramref name="export"/> to a host's callers.</summary>
    string Declare(WorkerJavaScriptExport export);
}
