// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>The entry of the worker host that serves any program: it reads the deployment manifest when it starts.</summary>
internal sealed class GeneralWorkerHostWriter : IWorkerHostSourceWriter
{
    public string Write(WorkerHostEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var imports = request.Imports.OrderBy(binding => binding.Module, StringComparer.Ordinal).ToArray();
        var capabilities = RawBrowserHostCapabilities.Select(request.HostingJavaScriptRoot, request.RequiredImportModules);
        var source = new StringBuilder();
        source.AppendLine(CultureInfo.InvariantCulture, $"import {{ bindWorkerImports, createBrowserRawExportSession, createWorkerSessionHost, mergeEnvironment }} from {JavaScriptRuntime.Quoted(JavaScriptRuntime.Worker)};");
        BrowserHostSource.AppendRawImports(source, JavaScriptRuntime.Worker, capabilities);
        BrowserHostSource.AppendManifestValidatorImport(source, request.ValidateDeploymentManifest);
        for (var index = 0; index < imports.Length; index++)
        {
            source.AppendLine(CultureInfo.InvariantCulture, $"import * as consumer{index} from {BrowserHostSource.ModuleSpecifier(imports[index].SourcePath)};");
        }
        source.AppendLine();
        BrowserHostSource.AppendDeepFreeze(source);
        source.AppendLine("const manifestUrl = new URL(\"./deployment.json\", import.meta.url).href;");
        source.AppendLine("let fatalScheduled = false;");
        source.AppendLine("function fatal(cause) {");
        source.AppendLine("  if (fatalScheduled) return;");
        source.AppendLine("  fatalScheduled = true;");
        source.AppendLine("  const error = cause instanceof Error ? cause : new Error(\"NetWasm worker failed\");");
        source.AppendLine("  queueMicrotask(() => { throw error; });");
        source.AppendLine("  globalThis.close();");
        source.AppendLine("}");
        source.AppendLine("function createConsumerModules(notify) {");
        for (var index = 0; index < imports.Length; index++)
        {
            source.AppendLine(CultureInfo.InvariantCulture, $"const imports{index} = bindWorkerImports(consumer{index}, notify);");
        }
        source.AppendLine("return Object.freeze({");
        for (var index = 0; index < imports.Length; index++)
        {
            var binding = imports[index];
            source.AppendLine(CultureInfo.InvariantCulture, $"  {BrowserHostSource.Json(binding.Module)}: Object.freeze({{");
            if (binding.BindsModule)
            {
                // Every function, and every object a dotted import reaches into, as "Format.wrap" reaches Format.
                source.AppendLine(CultureInfo.InvariantCulture, $"    ...Object.fromEntries(Object.entries(imports{index}).filter(([name, value]) => name !== \"createWorkerImports\" && (typeof value === \"function\" || value !== null && typeof value === \"object\"))),");
            }
            // A dotted import reaches into the module member its first name names, so the worker passes that member.
            foreach (var member in binding.Functions.Select(static name => name.Split('.')[0])
                         .Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal))
            {
                source.AppendLine(CultureInfo.InvariantCulture, $"    {BrowserHostSource.Json(member)}: imports{index}[{BrowserHostSource.Json(member)}],");
            }
            source.AppendLine("  }),");
        }
        source.AppendLine("}); }");
        if (capabilities.LinksFilesystem) BrowserHostSource.AppendFileMounts(source, worker: true);
        source.AppendLine("const configuration = Object.freeze({");
        BrowserHostSource.AppendConfiguration(source, "  ", [], request.Arguments, request.Environment,
            request.Clocks, request.Network, request.Randomness);
        source.AppendLine("});");
        source.AppendLine("function open(request) { const openSession = createBrowserRawExportSession({");
        source.AppendLine("  configuration: mergeEnvironment(configuration, request.environment),");
        source.AppendLine("  consumerModules: createConsumerModules(request.notify),");
        source.AppendLine("  manifestUrl,");
        source.AppendLine("  platform: Object.freeze({");
        BrowserHostSource.AppendRawPlatformMembers(source, "    ", capabilities);
        source.AppendLine("  }),");
        BrowserHostSource.AppendProviderCatalog(source, "  ", capabilities);
        BrowserHostSource.AppendManifestSnapshot(source, "  ", request.ValidateDeploymentManifest);
        source.AppendLine("  stderr: request.stderr,");
        source.AppendLine("  stdout: request.stdout,");
        source.AppendLine("});");
        source.AppendLine("return openSession({ startup: request.startup }); }");
        source.AppendLine("const host = createWorkerSessionHost({");
        source.AppendLine(CultureInfo.InvariantCulture, $"  files: {(capabilities.LinksFilesystem ? "fileMounts" : "null")},");
        source.AppendLine("  openSession: open,");
        source.AppendLine("  post: (message, transfer = []) => globalThis.postMessage(message, transfer),");
        source.AppendLine("  scope: globalThis,");
        source.AppendLine("  terminate: cause => cause === null ? globalThis.close() : fatal(cause),");
        source.AppendLine("});");
        source.AppendLine("globalThis.addEventListener(\"message\", event => { host.receive(event.data).catch(fatal); });");
        source.AppendLine("globalThis.addEventListener(\"messageerror\", () => fatal(new Error(\"Worker message could not be decoded\")));");
        return source.ToString();
    }
}
