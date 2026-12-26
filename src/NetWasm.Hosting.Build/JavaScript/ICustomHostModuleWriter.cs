// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface ICustomHostModuleWriter
{
    /// <summary>Completes a custom host's bundle with what changes from build to build.</summary>
    string Write(string bundle, IReadOnlyList<WorkerJavaScriptExport> exports, IReadOnlyList<PageHostFile> files);
}
