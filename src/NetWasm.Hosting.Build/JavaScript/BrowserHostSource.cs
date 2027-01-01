// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;
using System.Text.Json;
using NetWasm.Hosting.Execution;
using NetWasm.Hosting.Build;

namespace NetWasm.Hosting.Build.JavaScript;

/// <summary>
/// Source shared by every generated browser host: NetWasm's WASI 0.3 platform and
/// filesystem imports, the platform actions a hosting composition takes, and the
/// MSBuild-selected execution configuration.
/// </summary>
internal static class BrowserHostSource
{
    // A browser grants no host directories: its filesystem is the host's in-memory tree
    // (#142), a read-write root holding /tmp and what the page mounts. Its network is HTTP
    // over fetch; the WASI platform supplies it to an execution the network grant allows.
    // The promise of the build a site has now, which a hot-reload build's page asks for each time it opens the program.
    public const string ReadLatestStartup =
        $"fetch(new URL(\"./{DeploymentFileNames.Startup}\", import.meta.url), {{ cache: \"no-store\" }}).then(response => response.json())";

    private const string MemoryFilesystem =
        "createWasiFilesystem(Object.freeze({ hostFiles: fileMounts.hostFiles, preopens: Object.freeze([...preopens, " +
        "Object.freeze({ access: \"readWrite\", guestPath: \"/\", hostPath: \"/\" })]) }))";

    // A worker reads a picked File in place; the page copies it in when mounted.
    private const string WorkerBlobReader =
        "(blob, start, end) => new Uint8Array(new FileReaderSync().readAsArrayBuffer(blob.slice(start, end)))";

    // NetWasm.Toolchain.targets publishes the file beside the host. A browser may keep a failed import of an address, so
    // each attempt after the first has an address of its own.
    private const string LoadMounting =
        "attempt => import(new URL(\"./netwasm.file-mounting.mjs\", import.meta.url).href + (attempt === 0 ? \"\" : `?${attempt}`))";

    private const string FetchNetwork =
        "Object.freeze({ modules: createWasiHttpFetch(Object.freeze({ fetch: webPlatform.fetch })) })";

    private static readonly string[] WasiMembers =
    [
        $"createFilesystem: preopens => {MemoryFilesystem},",
        $"createImports: createWasiPlatform(Object.freeze({{ initialDirectory: null, network: {FetchNetwork} }})),",
    ];

    // The hosting module's web actions look their browser APIs up when they
    // run: a browser without one, or a page outside a secure context, still
    // imports the host and reports the failure from open() or run().
    private static readonly string[] WebMembers = ["...webPlatform,"];

    public static void AppendImports(StringBuilder source, string hostingRoot)
    {
        source.Append("import { webPlatform } from ")
            .Append(ModuleSpecifier(Path.Combine(hostingRoot, "browser-web-platform.mjs")))
            .AppendLine(";");
        source.Append("import { createWasiPlatform } from ")
            .Append(ModuleSpecifier(Path.Combine(hostingRoot, "wasi-platform.mjs")))
            .AppendLine(";");
        source.Append("import { createWasiFilesystem } from ")
            .Append(ModuleSpecifier(Path.Combine(hostingRoot, "wasi-filesystem.mjs")))
            .AppendLine(";");
        source.Append("import { createBrowserFileMounts } from ")
            .Append(ModuleSpecifier(Path.Combine(hostingRoot, "browser-file-mounts.mjs")))
            .AppendLine(";");
        source.Append("import { createWasiHttpFetch } from ")
            .Append(ModuleSpecifier(Path.Combine(hostingRoot, "wasi-http-fetch.mjs")))
            .AppendLine(";");
    }

    /// <summary>
    /// The host's in-memory file system (#142), declared before the platform that uses it. A page
    /// host exports its mount, unmount and sync actions; a worker host reads picked files, and uses private ones, in place.
    /// </summary>
    /// <remarks>
    /// Its creator is imported by the caller. With <paramref name="loadsMounting"/> the host has only the files in it, and
    /// imports the code that mounts more by its address: the bundler would put a module named in the import itself into the host.
    /// </remarks>
    public static void AppendFileMounts(StringBuilder source, string hostingRoot, bool worker, bool loadsMounting)
    {
        if (worker)
        {
            source.Append("import { openInPlace } from ")
                .Append(ModuleSpecifier(Path.Combine(hostingRoot, "browser-in-place-file.mjs"))).AppendLine(";");
        }

        source.Append("const fileMounts = ").Append(loadsMounting ? "createLoadedFileMounts" : "createBrowserFileMounts")
            .Append("(Object.freeze({ readBlobSync: ").Append(worker ? $"{WorkerBlobReader}, openInPlace" : "null, openInPlace: null")
            .Append(" })").Append(loadsMounting ? $", {LoadMounting}" : "").AppendLine(");");
        if (!worker) source.AppendLine("export const { mount, unmount, sync } = fileMounts;");
    }

    /// <summary>The export-session and execution platform: WASI and web actions together.</summary>
    public static void AppendPlatformMembers(StringBuilder source, string indent)
    {
        AppendWasiMembers(source, indent);
        AppendWebMembers(source, indent);
    }

    public static void AppendWasiMembers(StringBuilder source, string indent) =>
        AppendLines(source, indent, WasiMembers);

    public static void AppendWebMembers(StringBuilder source, string indent) =>
        AppendLines(source, indent, WebMembers);

    public static void AppendConfiguration(
        StringBuilder source,
        string indent,
        IEnumerable<NetWasmApplicationImport> applicationImports,
        IEnumerable<string> arguments,
        IReadOnlyCollection<WorkerEnvironmentVariable> environment,
        IEnumerable<string> clocks,
        string network,
        bool randomness)
    {
        var imports = applicationImports.ToArray();
        if (imports.Length == 0)
        {
            source.Append(indent).AppendLine("applicationImports: Object.freeze([]),");
        }
        else
        {
            source.Append(indent).AppendLine("applicationImports: Object.freeze([");
            foreach (var binding in imports)
            {
                source.Append(indent).Append("  Object.freeze({ module: ").Append(Json(binding.Module))
                    .Append(", artifactPath: ").Append(Json(binding.ArtifactPath))
                    .Append(", sha256: ").Append(Json(binding.Sha256)).AppendLine(" }),");
            }
            source.Append(indent).AppendLine("]),");
        }
        AppendArgumentsAndEnvironment(source, indent, arguments, environment);
        source.Append(indent).AppendLine("grants: Object.freeze({");
        source.Append(indent).Append("  clocks: Object.freeze(").Append(Json(clocks)).AppendLine("),");
        source.Append(indent).Append("  environment: Object.freeze(")
            .Append(Json(environment.Select(variable => variable.Name))).AppendLine("),");
        source.Append(indent).Append("  network: ").Append(Json(network)).AppendLine(",");
        source.Append(indent).AppendLine("  preopens: Object.freeze([]),");
        source.Append(indent).Append("  randomness: ").Append(randomness ? "true" : "false").AppendLine(",");
        // A browser has no working or temporary directory to grant.
        source.Append(indent).AppendLine("  temporaryDirectory: false,");
        source.Append(indent).AppendLine("  workingDirectory: false,");
        source.Append(indent).AppendLine("}),");
    }

    /// <summary>What the program reads as its command line and its environment.</summary>
    public static void AppendArgumentsAndEnvironment(
        StringBuilder source,
        string indent,
        IEnumerable<string> arguments,
        IEnumerable<WorkerEnvironmentVariable> environment)
    {
        source.Append(indent).Append("arguments: Object.freeze(").Append(Json(arguments)).AppendLine("),");
        source.Append(indent).AppendLine("environment: Object.freeze([");
        foreach (var variable in environment)
        {
            source.Append(indent).Append("  Object.freeze({ name: ").Append(Json(variable.Name))
                .Append(", value: ").Append(Json(variable.Value)).AppendLine(" }),");
        }
        source.Append(indent).AppendLine("]),");
    }

    /// <summary>The imports of a host written for one program: its hosting function, the program and the app's modules.</summary>
    public static void AppendProgramImports(
        StringBuilder source, string function, string root, HostProgramSource host, BrowserJavaScriptModule[] modules)
    {
        source.Append("import { ").Append(function).Append(" } from ")
            .Append(ModuleSpecifier(Path.Combine(host.HostingJavaScriptRoot, root))).AppendLine(";");
        source.Append("import { program } from ").Append(ModuleSpecifier(host.ProgramPath)).AppendLine(";");
        if (host.FileMounts)
        {
            source.Append(host.LoadsMounting ? "import { createLoadedFileMounts } from " : "import { createBrowserFileMounts } from ")
                .Append(ModuleSpecifier(Path.Combine(host.HostingJavaScriptRoot,
                    host.LoadsMounting ? "loaded-file-mounts.mjs" : "browser-file-mounts.mjs"))).AppendLine(";");
        }
        if (host.StackTraceNames)
        {
            source.Append("import { readOptionalStackTraceSymbols as readStackTraceNames } from ")
                .Append(ModuleSpecifier(Path.Combine(host.HostingJavaScriptRoot, "optional-symbol-sidecars.mjs"))).AppendLine(";");
        }
        if (host.TypeNames is { } names)
        {
            source.Append("import { ").Append(names.Function).Append(" as readTypeNames } from ")
                .Append(ModuleSpecifier(Path.Combine(host.HostingJavaScriptRoot, names.Module))).AppendLine(";");
        }
        AppendModuleImports(source, modules);
        source.AppendLine();
        if (host.FileMounts) AppendFileMounts(source, host.HostingJavaScriptRoot, host.Worker, host.LoadsMounting);
    }

    /// <summary>Imports each of the app's own modules as a namespace.</summary>
    public static void AppendModuleImports(StringBuilder source, IReadOnlyList<BrowserJavaScriptModule> modules)
    {
        for (var index = 0; index < modules.Count; index++)
        {
            source.Append("import * as consumer").Append(index).Append(" from ")
                .Append(ModuleSpecifier(modules[index].SourcePath)).AppendLine(";");
        }
    }

    /// <summary>The namespaces of <see cref="AppendModuleImports"/>, by module name.</summary>
    public static void AppendModules(StringBuilder source, string indent, IReadOnlyList<BrowserJavaScriptModule> modules)
    {
        source.Append(indent).AppendLine("modules: Object.freeze({");
        for (var index = 0; index < modules.Count; index++)
        {
            source.Append(indent).Append("  ").Append(Json(modules[index].Module)).Append(": consumer").Append(index).AppendLine(",");
        }
        source.Append(indent).AppendLine("}),");
    }

    public static string ModuleSpecifier(string path) =>
        Json(FileAddress.Of(path));

    private static void AppendLines(StringBuilder source, string indent, IEnumerable<string> lines)
    {
        foreach (var line in lines) source.Append(indent).AppendLine(line);
    }

    public static string Json(string value) => JsonSerializer.Serialize(value, HostingBuildJsonContext.Default.String);

    private static string Json(IEnumerable<string> values) => JsonSerializer.Serialize([.. values], HostingBuildJsonContext.Default.StringArray);
}
