// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal interface IUnsupportedJavaScriptExportDescriber
{
    /// <summary>Why a host cannot publish <paramref name="export"/>, or null when it can.</summary>
    string? Describe(WorkerJavaScriptExport export);
}
