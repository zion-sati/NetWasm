// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>
/// Writes the entry of the launcher that runs one program's Main in Node.js: for dotnet run, a test adapter, or whoever
/// starts the published folder. Each run's request has its arguments, its grants and the app's modules.
/// </summary>
internal sealed class LocalHostSourceWriter : IPageHostSourceWriter
{
    public string Write(PageHostEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ProgramPath);
        var modules = request.Modules.OrderBy(module => module.Module, StringComparer.Ordinal).ToArray();
        var (execution, root) = modules.Length == 0
            ? ("createLocalGeneratedNetWasmExecution", "local-generated-execution-root.mjs")
            : ("createLocalModulesNetWasmExecution", "local-modules-execution-root.mjs");
        var source = new StringBuilder("#!/usr/bin/env node\n");
        BrowserHostSource.AppendProgramImports(source, execution, root,
            new(request.HostingJavaScriptRoot, request.ProgramPath, FileMounts: false, Worker: false), []);
        source.AppendLine("import { fileURLToPath } from \"node:url\";");
        source.Append("import { runLocalNetWasmLauncher } from ")
            .Append(BrowserHostSource.ModuleSpecifier(Path.Combine(request.HostingJavaScriptRoot, "local-launcher-bootstrap.mjs")))
            .AppendLine(";");
        source.Append("await runLocalNetWasmLauncher(").Append(execution).Append("(program");
        AppendModules(source, modules);
        source.AppendLine("), fileURLToPath(import.meta.url));");
        return source.ToString();
    }

    // Each module is imported when the program starts, so one that cannot run in Node.js fails that run by its name.
    private static void AppendModules(StringBuilder source, BrowserJavaScriptModule[] modules)
    {
        if (modules.Length == 0) return;
        source.AppendLine(", {");
        foreach (var module in modules)
        {
            source.Append("  ").Append(BrowserHostSource.Json(module.Module)).Append(": () => import(")
                .Append(BrowserHostSource.ModuleSpecifier(module.SourcePath)).AppendLine("),");
        }
        source.Append('}');
    }
}
