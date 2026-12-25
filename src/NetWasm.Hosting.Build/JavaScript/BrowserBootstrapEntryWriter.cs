// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using NetWasm.Hosting.Build;

namespace NetWasm.Hosting.Build.JavaScript;

public sealed record BrowserJavaScriptModule(string Module, string SourcePath);

public sealed record BrowserBootstrapEntryRequest(
    string HostingBrowserModulePath,
    string OutputPath,
    ImmutableArray<BrowserJavaScriptModule> Modules = default)
{
    /// <summary>Whether a page may call <c>executeNetWasm</c> with a request of its own, besides the generated run().</summary>
    public bool ExportsExecution { get; init; } = true;
}

public interface IBrowserBootstrapEntryWriter
{
    void Write(BrowserBootstrapEntryRequest request);
}

public sealed class BrowserBootstrapEntryWriter : IBrowserBootstrapEntryWriter
{
    public void Write(BrowserBootstrapEntryRequest request)
    {
        Validate(request);
        var modules = request.Modules.IsDefault ? [] : request.Modules;
        var builder = new StringBuilder();
        builder.Append("import { createBrowserNetWasmBootstrap } from ")
            .Append(ModuleSpecifier(request.HostingBrowserModulePath)).AppendLine(";");
        builder.Append("import { createCommandRun } from ")
            .Append(ModuleSpecifier(Path.Combine(Path.GetDirectoryName(request.HostingBrowserModulePath)!, "command-run.mjs")))
            .AppendLine(";");
        BrowserHostSource.AppendImports(builder, Path.GetDirectoryName(request.HostingBrowserModulePath)!);
        foreach (var (module, index) in modules.Select((module, index) => (module, index)))
        {
            builder.Append("import * as consumerModule").Append(index).Append(" from ")
                .Append(ModuleSpecifier(module.SourcePath)).AppendLine(";");
        }
        builder.AppendLine();
        builder.AppendLine("const manifestUrl = new URL(\"./deployment.json\", import.meta.url).href;");
        BrowserHostSource.AppendFileMounts(builder, worker: false);
        builder.AppendLine("const wasi = Object.freeze({");
        BrowserHostSource.AppendWasiMembers(builder, "  ");
        builder.AppendLine("});");
        builder.AppendLine("const web = Object.freeze({");
        BrowserHostSource.AppendWebMembers(builder, "  ");
        builder.AppendLine("});");
        builder.AppendLine();
        var moduleBindings = string.Join(", ", modules.Select((module, index) =>
            $"[{JsonSerializer.Serialize(module.Module, HostingBuildJsonContext.Default.String)}]: consumerModule{index}"));
        if (request.ExportsExecution) builder.Append("export ");
        builder.AppendLine("const executeNetWasm = createBrowserNetWasmBootstrap({");
        builder.AppendLine("  manifestUrl,");
        builder.AppendLine("  wasi,");
        builder.AppendLine("  web,");
        builder.Append("}, Object.freeze({ ").Append(moduleBindings).AppendLine(" }));");
        // The generated <App>.mjs run() helper calls this with the build's request.
        builder.AppendLine("export const runNetWasm = createCommandRun(executeNetWasm);");
        var source = builder.ToString().TrimEnd('\r', '\n');
        Directory.CreateDirectory(Path.GetDirectoryName(request.OutputPath)!);
        File.WriteAllText(
            request.OutputPath,
            source.ReplaceLineEndings("\n") + "\n",
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    private static string ModuleSpecifier(string path) => BrowserHostSource.ModuleSpecifier(path);

    private static void Validate(BrowserBootstrapEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        foreach (var path in new[]
                 {
                     request.HostingBrowserModulePath,
                     request.OutputPath,
                 })
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            if (!Path.IsPathFullyQualified(path))
            {
                throw new ArgumentException(
                    "Browser bootstrap paths must be absolute.",
                    nameof(request));
            }
        }
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var module in request.Modules.IsDefault ? [] : request.Modules)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(module.Module);
            if (!names.Add(module.Module) || !Path.IsPathFullyQualified(module.SourcePath))
                throw new ArgumentException("Browser JavaScript module bindings must be unique and use absolute source paths.", nameof(request));
        }
    }
}
