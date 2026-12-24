// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Hosting.Build.JavaScript;

internal sealed class JavaScriptFacadeWriter : IJavaScriptFacadeWriter
{
    public void Write(string directory, string hostingRoot)
    {
        string Hosting(string file) => BrowserHostSource.ModuleSpecifier(Path.Combine(hostingRoot, file));
        string[] HostPlatform() =>
        [
            $"export {{ createWasiPlatform }} from {Hosting("wasi-platform.mjs")};",
            $"export {{ webPlatform }} from {Hosting("browser-web-platform.mjs")};",
        ];

        var facades = new Dictionary<string, string[]>(StringComparer.Ordinal)
        {
            [JavaScriptRuntime.Page] =
            [
                $"export {{ createPageSession }} from {Hosting("page-session-root.mjs")};",
                .. HostPlatform(),
            ],
            [JavaScriptRuntime.Worker] =
            [
                $"export {{ bindWorkerImports }} from {Hosting("worker-import-bindings.mjs")};",
                $"export {{ createBrowserRawExportSession }} from {Hosting("browser-raw-export-session.mjs")};",
                $"export {{ createWorkerSessionHost }} from {Hosting("worker-session-host.mjs")};",
                $"export {{ mergeEnvironment }} from {Hosting("session-options.mjs")};",
                .. HostPlatform(),
            ],
            [JavaScriptRuntime.WorkerClient] =
            [
                $"export {{ createWorkerSessionClient }} from {Hosting("worker-session-client.mjs")};",
                $"export {{ createWorkerFileMounts }} from {Hosting("worker-file-mounts.mjs")};",
            ],
            [JavaScriptRuntime.ManifestValidator] =
                [$"export {{ validateDeploymentManifest }} from {Hosting("deployment-manifest-validator.mjs")};"],
            [JavaScriptRuntime.Filesystem] =
            [
                $"export {{ createWasiFilesystem }} from {Hosting("wasi-filesystem.mjs")};",
                $"export {{ createBrowserFileMounts }} from {Hosting("browser-file-mounts.mjs")};",
                // Sidecars mount in the filesystem scope, so only an application with one loads their reader.
                $"export {{ createBrowserSidecarMaterializer }} from {Hosting("browser-sidecar-materializer.mjs")};",
            ],
            [JavaScriptRuntime.Http] = [$"export {{ createWasiHttpFetch }} from {Hosting("wasi-http-fetch.mjs")};"],
        };

        Directory.CreateDirectory(directory);
        foreach (var stale in Directory.EnumerateFiles(directory, "*.mjs")
                     .Where(path => !facades.ContainsKey(Path.GetFileNameWithoutExtension(path))))
        {
            File.Delete(stale);
        }
        foreach (var (name, lines) in facades)
        {
            File.WriteAllText(Path.Combine(directory, name + ".mjs"), string.Join('\n', lines) + "\n");
        }
    }
}
