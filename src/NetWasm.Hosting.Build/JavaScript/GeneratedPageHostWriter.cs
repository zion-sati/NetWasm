// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>The entry of a host built around the program's own import and export lines, for the hosting module it runs on.</summary>
/// <param name="root">The hosting module.</param>
/// <param name="loadsMounting">Whether the host is on a site, beside the file that mounts files.</param>
internal sealed class GeneratedPageHostWriter(string root, bool loadsMounting) : IPageHostSourceWriter
{
    private readonly string _root = root ?? throw new ArgumentNullException(nameof(root));

    public string Write(PageHostEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var modules = request.Modules.OrderBy(module => module.Module, StringComparer.Ordinal).ToArray();
        var source = new StringBuilder();
        BrowserHostSource.AppendProgramImports(source, "createHostPage", _root,
            new(request.HostingJavaScriptRoot, request.ProgramPath, request.FileMounts, Worker: false, request.StackTraceNames, request.TypeNames, LoadsMounting: loadsMounting), modules);
        source.AppendLine("export const openPage = createHostPage({");
        BrowserHostSource.AppendArgumentsAndEnvironment(source, "  ", request.Arguments, request.Environment);
        source.AppendLine("  baseUrl: import.meta.url,");
        if (request.FileMounts) source.AppendLine("  hostFiles: fileMounts.hostFiles,");
        BrowserHostSource.AppendModules(source, "  ", modules);
        source.AppendLine("  program,");
        if (request.StackTraceNames) source.AppendLine("  readStackTraceNames,");
        if (request.TypeNames is not null) source.AppendLine("  readTypeNames,");
        source.AppendLine("});");
        return source.ToString();
    }
}
