// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>
/// The entry of the host that runs a command program in a browser page or worker. <see cref="CommandHostModuleWriter"/>
/// adds the function that lists the build's files to the finished bundle, so an edit that changes no import bundles
/// nothing.
/// </summary>
internal sealed class CommandHostSourceWriter : IPageHostSourceWriter
{
    /// <summary>The function the entry calls and the bundler leaves alone, since nothing in the bundle declares it.</summary>
    public const string FilesFunction = "netWasmHostFiles";

    public string Write(PageHostEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var modules = request.Modules.OrderBy(module => module.Module, StringComparer.Ordinal).ToArray();
        var source = new StringBuilder();
        BrowserHostSource.AppendProgramImports(source, "createHostCommand", "host-command-browser.mjs",
            new(request.HostingJavaScriptRoot, request.ProgramPath, request.FileMounts, Worker: false, request.StackTraceNames, request.TypeNames, LoadsMounting: true), modules);
        source.AppendLine("export const run = createHostCommand({");
        BrowserHostSource.AppendArgumentsAndEnvironment(source, "  ", request.Arguments, request.Environment);
        source.AppendLine("  baseUrl: import.meta.url,");
        source.AppendLine($"  files: {FilesFunction}(),");
        if (request.FileMounts) source.AppendLine("  hostFiles: fileMounts.hostFiles,");
        BrowserHostSource.AppendModules(source, "  ", modules);
        source.AppendLine("  program,");
        if (request.StackTraceNames) source.AppendLine("  readStackTraceNames,");
        if (request.TypeNames is not null) source.AppendLine("  readTypeNames,");
        source.AppendLine("});");
        return source.ToString();
    }
}
