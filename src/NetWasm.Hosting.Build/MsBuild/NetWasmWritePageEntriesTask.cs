// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Frozen;
using System.Collections.Immutable;
using System.Text.Json;
using Microsoft.Build.Framework;
using NetWasm.Hosting.Build.JavaScript;
using NetWasm.Hosting.Build;

namespace NetWasm.Hosting.Build.MsBuild;

public sealed class NetWasmWritePageHostEntryTask : Microsoft.Build.Utilities.Task
{
    private readonly IPageEntryWriter _writer;

    public NetWasmWritePageHostEntryTask() : this(new PageEntryWriter()) { }

    internal NetWasmWritePageHostEntryTask(IPageEntryWriter writer)
    {
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    }

    [Required] public string HostingJavaScriptRoot { get; set; } = string.Empty;
    [Required] public string OutputPath { get; set; } = string.Empty;
    public ITaskItem[] Imports { get; set; } = [];
    public ITaskItem[] ImportModules { get; set; } = [];
    // The modules the program's JSHost.ImportAsync calls name.
    public ITaskItem[] ModuleImports { get; set; } = [];
    public ITaskItem[] Modules { get; set; } = [];
    public ITaskItem[] Arguments { get; set; } = [];
    public ITaskItem[] EnvironmentVariables { get; set; } = [];
    public ITaskItem[] Clocks { get; set; } = [];
    [Required] public string Network { get; set; } = string.Empty;
    public bool Randomness { get; set; }
    public ITaskItem[] RequiredImportModules { get; set; } = [];
    public bool ValidateDeploymentManifest { get; set; } = true;
    // browser, node for a host that Node.js code imports, custom for one whose caller loads the program, command for one
    // that runs the program's Main in a page, or local for one that runs it on this machine.
    public string Platform { get; set; } = "browser";
    // The module NetWasmWriteHostProgramTask generated, or empty for the host that serves any program.
    public string ProgramPath { get; set; } = string.Empty;
    // Whether that program uses files, which its host then mounts.
    public bool FileMounts { get; set; }
    // The parts of a split program that load later. A custom host gets a function of its caller for them.
    public ITaskItem[] LazyPieces { get; set; } = [];

    public override bool Execute()
    {
        try
        {
            var platform = Platform switch
            {
                "browser" => PageHostPlatform.Browser,
                "node" => PageHostPlatform.Node,
                "custom" => PageHostPlatform.Custom,
                "command" => PageHostPlatform.Command,
                "local" => PageHostPlatform.Local,
                _ => throw new InvalidTaskInputException($"Page host platform '{Platform}' must be browser, node, custom, command or local."),
            };
            // A page may supply a required module to open() instead of bundling
            // it. A declared module that no import uses, such as one for a
            // feature trimming removed, is left out: the page pays for what it uses.
            var required = Imports.Select(item => JavaScriptExportItems.RequiredMetadata(item, "Module"))
                .Concat(ImportModules.Select(item => item.ItemSpec))
                .Concat(ModuleImports.Select(item => item.ItemSpec))
                .ToHashSet(StringComparer.Ordinal);
            var modules = Modules
                .Select(item => new BrowserJavaScriptModule(
                    JavaScriptExportItems.RequiredMetadata(item, "Module"),
                    Path.GetFullPath(item.ItemSpec)))
                .Where(module => required.Contains(module.Module))
                .ToImmutableArray();
            _writer.WriteHost(new(
                Path.GetFullPath(HostingJavaScriptRoot),
                Path.GetFullPath(OutputPath),
                modules,
                [.. Arguments.Select(item => item.ItemSpec)],
                [.. EnvironmentVariables.Select(item => new WorkerEnvironmentVariable(
                    item.ItemSpec,
                    item.GetMetadata("Value")))],
                [.. Clocks.Select(item => item.ItemSpec)],
                Network,
                Randomness,
                [.. RequiredImportModules.Select(item => item.ItemSpec)],
                ValidateDeploymentManifest,
                platform)
            {
                ProgramPath = ProgramPath.Length == 0 ? null : Path.GetFullPath(ProgramPath),
                FileMounts = FileMounts,
                LazyPieces = LazyPieces.Length != 0,
            });
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK077: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }
}

public sealed class NetWasmWritePageModuleTask : Microsoft.Build.Utilities.Task
{
    private readonly IPageEntryWriter _writer;
    private readonly IPageHostFileSelector _files;

    public NetWasmWritePageModuleTask() : this(new PageEntryWriter(), new PageHostFileSelector()) { }

    internal NetWasmWritePageModuleTask(IPageEntryWriter writer, IPageHostFileSelector files)
    {
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    [Required] public string PageFileName { get; set; } = string.Empty;
    [Required] public string BuildFingerprint { get; set; } = string.Empty;
    [Required] public string ManifestSha256 { get; set; } = string.Empty;
    [Required] public string OutputPath { get; set; } = string.Empty;
    [Required] public string DeclarationPath { get; set; } = string.Empty;
    [Required] public ITaskItem[] Exports { get; set; } = [];
    public ITaskItem[] RequiredImportModules { get; set; } = [];

    // A browser page's startup downloads: the runtime module URLs its bundle imports, relative to the module, and
    // the deployment's artifacts (RelativePath and Role). Node.js code passes neither.
    public ITaskItem[] RuntimeModules { get; set; } = [];
    public ITaskItem[] DeploymentArtifacts { get; set; } = [];
    // The published files (RelativePath, Role and Sha256), for a generated host, which the module lists its files for.
    public ITaskItem[] PublishedFiles { get; set; } = [];
    // Of a hot-reload build, whose edits replace the site's files under the page.
    public bool OpensLatestBuild { get; set; }
    // Whether the program of a generated host uses files, which the module then mounts.
    public bool FileMounts { get; set; }

    public override bool Execute()
    {
        try
        {
            _writer.WriteModule(new(
                PageFileName,
                BuildFingerprint,
                ManifestSha256,
                Path.GetFullPath(OutputPath),
                Path.GetFullPath(DeclarationPath),
                JavaScriptExportItems.Read(Exports))
            {
                // The host that serves any program mounts files for each one that links a file system interface (#142). A
                // generated host knows whether its program does more than read its own files.
                FileMounts = PublishedFiles.Length == 0
                    ? RequiredImportModules.Any(item => item.ItemSpec.StartsWith("wasi:filesystem/", StringComparison.Ordinal))
                    : FileMounts,
                StartupLoad = DeploymentArtifacts.Length == 0 ? null : new(
                    [.. RuntimeModules.Select(item => item.ItemSpec)],
                    PageStartupArtifacts.Select(DeploymentArtifacts)),
                OpensLatestBuild = OpensLatestBuild,
                HostFiles = PublishedFiles.Length == 0 ? null : _files.Select(PublishedFiles),
            });
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK078: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }
}

/// <summary>
/// Selects the deployment artifacts a browser page's runtime fetches at every startup: the application, its raw
/// adapter, runtime layout and interop manifest, and the sidecars it mounts (symbols and time zone data, whatever TZ
/// names). The hosting bundles are modules, so they are not prefetched.
/// </summary>
internal static class PageStartupArtifacts
{
    private static readonly FrozenSet<string> StartupRoles = FrozenSet.ToFrozenSet(
        ["application", "raw-adapter", "runtime-layout", "interop-manifest", "type-symbols", "method-symbols",
            "timezone-data"],
        StringComparer.Ordinal);

    public static ImmutableArray<string> Select(IEnumerable<ITaskItem> artifacts) =>
        [.. artifacts
            .Where(item => StartupRoles.Contains(JavaScriptExportItems.RequiredMetadata(item, "Role")))
            .Select(item => JavaScriptExportItems.RequiredMetadata(item, "RelativePath").Replace('\\', '/'))];
}

/// <summary>Reads the export items <c>NetWasmReadHostInteropManifestTask</c> emits.</summary>
internal static class JavaScriptExportItems
{
    public static ImmutableArray<WorkerJavaScriptExport> Read(IEnumerable<ITaskItem> items) =>
        [.. items.Select(item => new WorkerJavaScriptExport(
            RequiredMetadata(item, "Name"),
            ReadSignature(item.GetMetadata("Parameters")),
            RequiredMetadata(item, "Result"),
            string.IsNullOrWhiteSpace(item.GetMetadata("AsyncReturn")) ? null : item.GetMetadata("AsyncReturn"))
        {
            ParameterNames = string.IsNullOrWhiteSpace(item.GetMetadata("ParameterNames"))
                ? []
                : ReadSignature(item.GetMetadata("ParameterNames")),
            NonNullableParameters = string.IsNullOrWhiteSpace(item.GetMetadata("NonNullableParameters"))
                ? []
                : [.. JsonSerializer.Deserialize(item.GetMetadata("NonNullableParameters"), HostingBuildJsonContext.Default.BooleanArray)
                    ?? throw new ArgumentException("JavaScript export nullability must be a JSON array.")],
            NonNullableResult = item.GetMetadata("NonNullableResult") == "true",
        })];

    public static string RequiredMetadata(ITaskItem item, string name)
    {
        var value = item.GetMetadata(name);
        return string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"JavaScript item metadata '{name}' is required.")
            : value;
    }

    private static ImmutableArray<string> ReadSignature(string json)
    {
        var values = JsonSerializer.Deserialize(json, HostingBuildJsonContext.Default.StringArray) ??
            throw new ArgumentException("JavaScript export signatures must be JSON arrays.");
        if (values.Any(value => value is null))
        {
            throw new ArgumentException("JavaScript export signatures cannot contain null.");
        }
        return [.. values];
    }
}
