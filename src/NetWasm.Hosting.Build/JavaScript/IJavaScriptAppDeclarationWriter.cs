// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface IJavaScriptAppDeclarationWriter
{
    /// <summary>
    /// Writes the TypeScript types of an app: the options it opens with, and its exports, <c>close()</c> and
    /// <c>failure</c>.
    /// </summary>
    string Write(IEnumerable<WorkerJavaScriptExport> exports);
}
