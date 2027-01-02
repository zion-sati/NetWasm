// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>
/// The entry of a host whose caller loads the module and its files. What changes with each build comes from a function
/// that <see cref="CustomHostModuleWriter"/> adds to the finished bundle, so an edit that changes no import or export
/// bundles nothing.
/// </summary>
internal sealed class CustomHostSourceWriter : IPageHostSourceWriter
{
    /// <summary>The function the entry calls and the bundler leaves alone, since nothing in the bundle declares it.</summary>
    public const string BuildFunction = "netWasmHostBuild";

    public string Write(PageHostEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var modules = request.Modules.OrderBy(module => module.Module, StringComparer.Ordinal).ToArray();
        var source = new StringBuilder();
        BrowserHostSource.AppendProgramImports(source, "createCustomHost", "host-custom.mjs",
            new(request.HostingJavaScriptRoot, request.ProgramPath, request.FileMounts, Worker: false, request.StackTraceNames, request.TypeNames, LoadsMounting: false), modules);
        if (request.LazyPieces)
        {
            source.Append("import { takePieceLoader } from ").Append(BrowserHostSource.ModuleSpecifier(
                Path.Combine(request.HostingJavaScriptRoot, "host-given-pieces.mjs"))).AppendLine(";");
        }
        source.AppendLine($"const build = {BuildFunction}();");
        source.AppendLine("export const files = build.files;");
        source.AppendLine("export const createHost = createCustomHost({");
        BrowserHostSource.AppendArgumentsAndEnvironment(source, "  ", request.Arguments, request.Environment);
        source.AppendLine("  exports: build.exports,");
        source.AppendLine("  files,");
        if (request.FileMounts) source.AppendLine("  hostFiles: fileMounts.hostFiles,");
        BrowserHostSource.AppendModules(source, "  ", modules);
        source.AppendLine("  program,");
        if (request.StackTraceNames) source.AppendLine("  readStackTraceNames,");
        if (request.TypeNames is not null) source.AppendLine("  readTypeNames,");
        if (request.LazyPieces) source.AppendLine("  takePieceLoader,");
        source.AppendLine("});");
        return source.ToString();
    }
}
