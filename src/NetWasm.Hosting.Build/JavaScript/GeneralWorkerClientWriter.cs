// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text;
using System.Text.Json;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>The client of the worker host that serves any program.</summary>
internal sealed class GeneralWorkerClientWriter : IWorkerClientSourceWriter
{
    private readonly IJavaScriptExportParameterNamer _names;

    public GeneralWorkerClientWriter(IJavaScriptExportParameterNamer names)
    {
        _names = names ?? throw new ArgumentNullException(nameof(names));
    }

    public string Write(WorkerClientEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var exports = request.Exports.OrderBy(export => export.Name, StringComparer.Ordinal).ToArray();
        var operations = JsonSerializer.Serialize([.. exports.Select(export => export.Name)], HostingBuildJsonContext.Default.StringArray);
        var source = new StringBuilder();
        var clientImports = request.FileMounts ? "createWorkerFileMounts, createWorkerSessionClient" : "createWorkerSessionClient";
        source.AppendLine(CultureInfo.InvariantCulture, $"import {{ {clientImports} }} from {JavaScriptRuntime.Quoted(JavaScriptRuntime.WorkerClient)};");
        source.AppendLine();
        source.AppendLine(CultureInfo.InvariantCulture, $"const operations = Object.freeze({operations});");
        if (request.FileMounts) WorkerClientFileMounts.AppendModuleScope(source);
        source.AppendLine("export async function createWorker(options = {}) {");
        source.AppendLine("  const onNotification = options.onNotification ?? null;");
        source.AppendLine("  if (onNotification !== null && typeof onNotification !== \"function\") throw new TypeError(\"worker notification handler must be a function\");");
        source.AppendLine(CultureInfo.InvariantCulture, $"  const worker = new Worker(new URL({BrowserHostSource.Json("./" + request.WorkerFileName)}, import.meta.url), {{ type: \"module\" }});");
        source.AppendLine("  const session = createWorkerSessionClient({");
        source.AppendLine("    operations, onNotification,");
        source.AppendLine("    environment: options.environment, stderr: options.stderr, stdout: options.stdout,");
        source.AppendLine("    startup: Object.freeze({");
        source.AppendLine(CultureInfo.InvariantCulture, $"      buildFingerprint: {BrowserHostSource.Json(request.BuildFingerprint)},");
        source.AppendLine(CultureInfo.InvariantCulture, $"      manifestSha256: {BrowserHostSource.Json(request.ManifestSha256)},");
        source.AppendLine("    }),");
        source.AppendLine("    worker,");
        source.AppendLine("  });");
        source.AppendLine("  await session.ready;");
        if (request.FileMounts) WorkerClientFileMounts.AppendAttach(source, "  ");
        source.AppendLine("  return Object.freeze({");
        foreach (var export in exports)
        {
            var arguments = string.Join(", ", _names.Name(export));
            var parameters = string.IsNullOrEmpty(arguments)
                ? "options"
                : $"{arguments}, options";
            source.AppendLine(CultureInfo.InvariantCulture, $"    {BrowserHostSource.Json(export.Name)}: ({parameters}) => session.invoke({BrowserHostSource.Json(export.Name)}, [{arguments}], options),");
        }
        source.Append("    ").AppendLine(request.FileMounts ? WorkerClientFileMounts.Dispose : "dispose: () => session.dispose(),");
        source.Append("    ").AppendLine(request.FileMounts ? WorkerClientFileMounts.Terminate : "terminate: () => session.terminate(),");
        source.AppendLine("  });");
        source.AppendLine("}");
        return source.ToString();
    }
}
