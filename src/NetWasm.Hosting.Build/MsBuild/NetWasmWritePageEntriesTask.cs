// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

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
    // browser, browser-hot-reload for the page of a hot-reload build, node for a host that Node.js code imports, custom for one whose caller loads the program, command for one
    // that runs the program's Main in a page, or local for one that runs it on this machine.
    public string Platform { get; set; } = "browser";
    // The module NetWasmWriteHostProgramTask generated.
    [Required] public string ProgramPath { get; set; } = string.Empty;
    // Whether that program uses files, which its host then mounts.
    public bool FileMounts { get; set; }
    // The parts of a split program that load later. A custom host gets a function of its caller for them.
    public ITaskItem[] LazyPieces { get; set; } = [];
    // Whether the build publishes the stack traces' names, which the host then reads.
    public bool StackTraceNames { get; set; }
    // The type names the build publishes, which the host then reads: json, symbols for the type-symbols sidecar, or empty.
    public string TypeNames { get; set; } = string.Empty;

    public override bool Execute()
    {
        try
        {
            var platform = Platform switch
            {
                "browser" => PageHostPlatform.Browser,
                "browser-hot-reload" => PageHostPlatform.BrowserHotReload,
                "node" => PageHostPlatform.Node,
                "custom" => PageHostPlatform.Custom,
                "command" => PageHostPlatform.Command,
                "local" => PageHostPlatform.Local,
                _ => throw new InvalidTaskInputException($"Page host platform '{Platform}' must be browser, browser-hot-reload, node, custom, command or local."),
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
                Path.GetFullPath(ProgramPath),
                platform)
            {
                FileMounts = FileMounts,
                LazyPieces = LazyPieces.Length != 0,
                StackTraceNames = StackTraceNames,
                TypeNames = TypeNameReader.For(TypeNames),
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
    [Required] public string OutputPath { get; set; } = string.Empty;
    [Required] public string DeclarationPath { get; set; } = string.Empty;
    [Required] public ITaskItem[] Exports { get; set; } = [];
    // The published files (RelativePath, Role, Sha256 and Size), which the module lists for its host.
    [Required] public ITaskItem[] PublishedFiles { get; set; } = [];
    // Whether a browser page loads the module, which then starts every startup download at once. Node.js code imports it.
    public bool StartsDownloads { get; set; }
    // Of a hot-reload build, whose edits replace the site's files under the page.
    public bool OpensLatestBuild { get; set; }
    // Whether the program uses files, which the module then mounts.
    public bool FileMounts { get; set; }

    public override bool Execute()
    {
        try
        {
            _writer.WriteModule(new(
                PageFileName,
                Path.GetFullPath(OutputPath),
                Path.GetFullPath(DeclarationPath),
                JavaScriptExportItems.Read(Exports),
                _files.Select(PublishedFiles))
            {
                FileMounts = FileMounts,
                StartsDownloads = StartsDownloads,
                OpensLatestBuild = OpensLatestBuild,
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
