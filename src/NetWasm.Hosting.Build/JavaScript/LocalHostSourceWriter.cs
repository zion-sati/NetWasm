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
        var source = new StringBuilder("#!/usr/bin/env node\n");
        BrowserHostSource.AppendProgramImports(source, "createLocalGeneratedNetWasmExecution", "local-generated-execution-root.mjs",
            new(request.HostingJavaScriptRoot, request.ProgramPath, FileMounts: false, Worker: false), []);
        source.AppendLine("import { fileURLToPath } from \"node:url\";");
        source.Append("import { runLocalNetWasmLauncher } from ")
            .Append(BrowserHostSource.ModuleSpecifier(Path.Combine(request.HostingJavaScriptRoot, "local-launcher-bootstrap.mjs")))
            .AppendLine(";");
        source.AppendLine("await runLocalNetWasmLauncher(createLocalGeneratedNetWasmExecution(program), fileURLToPath(import.meta.url));");
        return source.ToString();
    }
}
