// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface ICustomHostDeclarationWriter
{
    /// <summary>
    /// Writes the TypeScript types of <c>createHost()</c> and <c>files</c>, for the files this app has, and of the
    /// functions that mount files, for an app that uses them.
    /// </summary>
    string Write(IReadOnlyList<WorkerJavaScriptExport> exports, IReadOnlyList<PageHostFile> files, bool fileMounts);
}
