// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>The client of a generated worker host, which it gives the build's files and exports.</summary>
internal sealed class GeneratedWorkerClientWriter : IWorkerClientSourceWriter
{
    private readonly IWorkerFactoryWriter _factories;

    public GeneratedWorkerClientWriter(IWorkerFactoryWriter factories)
    {
        _factories = factories ?? throw new ArgumentNullException(nameof(factories));
    }

    public string Write(WorkerClientEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var source = new StringBuilder();
        AppendImport(source, request, "createWorkerFactory", "host-worker-client.mjs");
        if (request.FileMounts) AppendImport(source, request, "createWorkerFileMounts", "worker-file-mounts.mjs");
        source.AppendLine();
        if (request.FileMounts) WorkerClientFileMounts.AppendModuleScope(source);
        return source.Append(_factories.Write(request, Factory(request))).ToString();
    }

    private static string Factory(WorkerClientEntryRequest request)
    {
        var source = new StringBuilder();
        source.AppendLine("createWorkerFactory({");
        source.AppendLine("  exports: Object.freeze({");
        foreach (var export in request.Exports.OrderBy(export => export.Name, StringComparer.Ordinal))
        {
            source.AppendLine(CultureInfo.InvariantCulture, $"    {BrowserHostSource.Json(export.Name)}: {export.Parameters.Length},");
        }
        source.AppendLine("  }),");
        if (request.FileMounts) source.AppendLine("  fileMounts,");
        source.AppendLine("  files,");
        // The bundler of the app that uses the client finds the worker's script by this text.
        source.AppendLine(CultureInfo.InvariantCulture,
            $"  startWorker: () => new Worker(new URL({BrowserHostSource.Json("./" + request.WorkerFileName)}, import.meta.url), {{ type: \"module\" }}),");
        return source.Append("})").ToString();
    }

    private static void AppendImport(StringBuilder source, WorkerClientEntryRequest request, string function, string file) =>
        source.Append("import { ").Append(function).Append(" } from ")
            .Append(BrowserHostSource.ModuleSpecifier(Path.Combine(request.HostingJavaScriptRoot, file))).AppendLine(";");
}
