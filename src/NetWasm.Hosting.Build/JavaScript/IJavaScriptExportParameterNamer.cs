// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Hosting.Build.JavaScript;

internal interface IJavaScriptExportParameterNamer
{
    /// <summary>The parameter names a host's generated members use for <paramref name="export"/>.</summary>
    ImmutableArray<string> Name(WorkerJavaScriptExport export);
}
