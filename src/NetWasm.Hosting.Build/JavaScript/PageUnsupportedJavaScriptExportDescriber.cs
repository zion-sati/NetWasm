// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

// A page shares its realm with the program, so every value passes.
internal sealed class PageUnsupportedJavaScriptExportDescriber : IUnsupportedJavaScriptExportDescriber
{
    public string? Describe(WorkerJavaScriptExport export) => null;
}
