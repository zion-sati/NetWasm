// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

internal sealed class JavaScriptAppDeclarationWriter : IJavaScriptAppDeclarationWriter
{
    private readonly IJavaScriptExportDeclarer _exports;

    public JavaScriptAppDeclarationWriter(IJavaScriptExportDeclarer exports) =>
        _exports = exports ?? throw new ArgumentNullException(nameof(exports));

    public string Write(IEnumerable<WorkerJavaScriptExport> exports)
    {
        ArgumentNullException.ThrowIfNull(exports);
        var source = new StringBuilder();
        source.AppendLine("export interface NetWasmPagePlatformHooks {");
        source.AppendLine("  now?: () => number;");
        source.AppendLine("  random?: (bytes: Uint8Array) => void;");
        source.AppendLine("}");
        source.AppendLine("export interface NetWasmPageOpenOptions {");
        source.AppendLine("  environment?: Record<string, string>;");
        source.AppendLine("  modules?: Record<string, object>;");
        source.AppendLine("  onNotification?: (value: { operation: string; arguments: unknown[] }) => void | Promise<void>;");
        source.AppendLine("  platform?: NetWasmPagePlatformHooks;");
        source.AppendLine("  stderr?: (line: string) => void;");
        source.AppendLine("  stdout?: (line: string) => void;");
        source.AppendLine("}");
        source.AppendLine("export interface NetWasmCallOptions {");
        source.AppendLine("  signal?: AbortSignal;");
        source.AppendLine("}");
        source.AppendLine("export interface NetWasmPageModule {");
        foreach (var export in exports) source.Append("  ").AppendLine(_exports.Declare(export));
        source.AppendLine("  close(): Promise<void>;");
        source.AppendLine("  readonly failure: Promise<unknown>;");
        source.AppendLine("}");
        return source.ToString();
    }
}
