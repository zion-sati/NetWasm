// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Build.JavaScript;

// The generated client's arrow functions take a trailing options argument and call session.
internal sealed class WorkerJavaScriptExportParameterNamer : IJavaScriptExportParameterNamer
{
    public ImmutableArray<string> Name(WorkerJavaScriptExport export) =>
        JavaScriptParameterNames.Resolve(export.ParameterNames, export.Parameters.Length, ["options", "session"]);
}
