// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>The entry of a worker host built around the program's own import and export lines.</summary>
internal sealed class GeneratedWorkerHostWriter : IWorkerHostSourceWriter
{
    public string Write(WorkerHostEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentException.ThrowIfNullOrWhiteSpace(request.ProgramPath);
        var modules = request.Imports.OrderBy(binding => binding.Module, StringComparer.Ordinal)
            .Select(binding => new BrowserJavaScriptModule(binding.Module, binding.SourcePath)).ToArray();
        var source = new StringBuilder();
        BrowserHostSource.AppendProgramImports(source, "startHostWorker", "host-worker-browser.mjs",
            new(request.HostingJavaScriptRoot, request.ProgramPath, request.FileMounts, Worker: true), modules);
        source.AppendLine("startHostWorker({");
        BrowserHostSource.AppendArgumentsAndEnvironment(source, "  ", request.Arguments, request.Environment);
        source.AppendLine("  baseUrl: import.meta.url,");
        if (request.FileMounts) source.AppendLine("  fileMounts,");
        BrowserHostSource.AppendModules(source, "  ", modules);
        source.AppendLine("  program,");
        source.AppendLine("});");
        return source.ToString();
    }
}
