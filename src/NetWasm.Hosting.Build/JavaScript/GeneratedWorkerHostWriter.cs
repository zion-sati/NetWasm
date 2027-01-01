// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>The entry of a worker host built around the program's own import and export lines, for the hosting module it runs on.</summary>
internal sealed class GeneratedWorkerHostWriter(string root) : IWorkerHostSourceWriter
{
    private readonly string _root = root ?? throw new ArgumentNullException(nameof(root));

    public string Write(WorkerHostEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var modules = request.Modules.OrderBy(module => module.Module, StringComparer.Ordinal).ToArray();
        var source = new StringBuilder();
        BrowserHostSource.AppendProgramImports(source, "startHostWorker", _root,
            new(request.HostingJavaScriptRoot, request.ProgramPath, request.FileMounts, Worker: true, request.StackTraceNames, request.TypeNames, LoadsMounting: true), modules);
        source.AppendLine("startHostWorker({");
        BrowserHostSource.AppendArgumentsAndEnvironment(source, "  ", request.Arguments, request.Environment);
        source.AppendLine("  baseUrl: import.meta.url,");
        if (request.FileMounts) source.AppendLine("  fileMounts,");
        BrowserHostSource.AppendModules(source, "  ", modules);
        source.AppendLine("  program,");
        if (request.StackTraceNames) source.AppendLine("  readStackTraceNames,");
        if (request.TypeNames is not null) source.AppendLine("  readTypeNames,");
        source.AppendLine("});");
        return source.ToString();
    }
}
