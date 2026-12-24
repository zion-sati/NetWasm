// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Build.JavaScript;

// An asynchronous export takes a trailing options argument.
internal sealed class PageJavaScriptExportParameterNamer : IJavaScriptExportParameterNamer
{
    public ImmutableArray<string> Name(WorkerJavaScriptExport export) =>
        JavaScriptParameterNames.Resolve(export.ParameterNames, export.Parameters.Length,
            export.AsyncReturn is null ? [] : ["options"]);
}
