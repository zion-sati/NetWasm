// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>The entry of the host that serves any program: it reads the deployment manifest when it starts.</summary>
internal sealed class GeneralPageHostWriter : IPageHostSourceWriter
{
    public string Write(PageHostEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        var modules = request.Modules.OrderBy(module => module.Module, StringComparer.Ordinal).ToArray();
        var capabilities = RawBrowserHostCapabilities.Select(request.HostingJavaScriptRoot, request.RequiredImportModules);
        var source = new StringBuilder();
        if (request.Platform == PageHostPlatform.Node)
        {
            // A Node.js host is one self-contained bundle of the hosting sources.
            source.Append("import { createPageSession } from ")
                .Append(BrowserHostSource.ModuleSpecifier(
                    Path.Combine(request.HostingJavaScriptRoot, "page-session-root.mjs"))).AppendLine(";");
            BrowserHostSource.AppendNodeRawImports(source, request.HostingJavaScriptRoot, capabilities,
                request.ValidateDeploymentManifest);
        }
        else
        {
            source.Append("import { createPageSession } from ")
                .Append(JavaScriptRuntime.Quoted(JavaScriptRuntime.Page)).AppendLine(";");
            BrowserHostSource.AppendRawImports(source, JavaScriptRuntime.Page, capabilities);
            BrowserHostSource.AppendManifestValidatorImport(source, request.ValidateDeploymentManifest);
        }
        BrowserHostSource.AppendModuleImports(source, modules);
        source.AppendLine();
        BrowserHostSource.AppendDeepFreeze(source);
        if (capabilities.LinksFilesystem) BrowserHostSource.AppendFileMounts(source, worker: false);
        source.AppendLine("export const openPage = createPageSession({");
        source.AppendLine("  configuration: Object.freeze({");
        BrowserHostSource.AppendConfiguration(source, "    ", [], request.Arguments, request.Environment,
            request.Clocks, request.Network, request.Randomness);
        source.AppendLine("  }),");
        source.Append("  manifestUrl: new URL(").Append(BrowserHostSource.Json("./" + DeploymentFileNames.Manifest))
            .AppendLine(", import.meta.url).href,");
        BrowserHostSource.AppendModules(source, "  ", modules);
        source.AppendLine("  platform: Object.freeze({");
        BrowserHostSource.AppendRawPlatformMembers(source, "    ", capabilities);
        source.AppendLine("  }),");
        BrowserHostSource.AppendProviderCatalog(source, "  ", capabilities);
        BrowserHostSource.AppendManifestSnapshot(source, "  ", request.ValidateDeploymentManifest);
        source.AppendLine("});");
        return source.ToString();
    }
}
