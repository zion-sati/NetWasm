// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text.Json;
using Microsoft.Build.Framework;
using NetWasm.Hosting.Build.JavaScript;
using NetWasm.Hosting.Build.Deployment;
using NetWasm.Hosting.Execution;

namespace NetWasm.Hosting.Build.MsBuild;

public sealed class NetWasmWriteWorkerHostEntryTask : Microsoft.Build.Utilities.Task
{
    private readonly IWorkerEntryWriter _writer;

    public NetWasmWriteWorkerHostEntryTask() : this(new WorkerEntryWriter()) { }

    internal NetWasmWriteWorkerHostEntryTask(IWorkerEntryWriter writer)
    {
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    }

    [Required] public string HostingJavaScriptRoot { get; set; } = string.Empty;
    [Required] public string OutputPath { get; set; } = string.Empty;
    public ITaskItem[] Imports { get; set; } = [];
    public ITaskItem[] ImportModules { get; set; } = [];
    // The modules the program's JSHost.ImportAsync calls name: each is bound whole, as the import hands the program
    // the module itself.
    public ITaskItem[] ModuleImports { get; set; } = [];
    public ITaskItem[] Modules { get; set; } = [];
    public ITaskItem[] Arguments { get; set; } = [];
    public ITaskItem[] EnvironmentVariables { get; set; } = [];
    public ITaskItem[] Clocks { get; set; } = [];
    [Required] public string Network { get; set; } = string.Empty;
    public bool Randomness { get; set; }
    public ITaskItem[] RequiredImportModules { get; set; } = [];
    public bool ValidateDeploymentManifest { get; set; } = true;
    // The module NetWasmWriteHostProgramTask generated, or empty for the host that serves any program.
    public string ProgramPath { get; set; } = string.Empty;
    // Whether that program uses files, which the page then mounts.
    public bool FileMounts { get; set; }

    public override bool Execute()
    {
        try
        {
            var importModules = ImportModules.Concat(ModuleImports).Select(item => item.ItemSpec).ToHashSet(StringComparer.Ordinal);
            var requiredModules = Imports.Select(item => RequiredMetadata(item, "Module"))
                .Concat(importModules)
                .ToHashSet(StringComparer.Ordinal);
            // A declared module that no import uses, such as one for a feature
            // trimming removed, is left out: the worker pays for what it uses.
            var modules = Modules.ToDictionary(
                item => RequiredMetadata(item, "Module"),
                item => Path.GetFullPath(item.ItemSpec),
                StringComparer.Ordinal);
            var functions = Imports.GroupBy(
                    item => RequiredMetadata(item, "Module"),
                    StringComparer.Ordinal)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(item => RequiredMetadata(item, "Function"))
                        .Distinct(StringComparer.Ordinal).ToImmutableArray(),
                    StringComparer.Ordinal);
            var imports = requiredModules.Order(StringComparer.Ordinal)
                .Select(module => new WorkerJavaScriptImport(
                    module,
                    modules.TryGetValue(module, out var path)
                        ? path
                        : throw new ArgumentException(
                            $"Worker JavaScript module '{module}' has no source binding."),
                    functions.GetValueOrDefault(module, []))
                {
                    BindsModule = importModules.Contains(module),
                })
                .ToImmutableArray();
            _writer.WriteHost(new(
                Path.GetFullPath(HostingJavaScriptRoot),
                Path.GetFullPath(OutputPath),
                imports,
                [.. Arguments.Select(item => item.ItemSpec)],
                [.. EnvironmentVariables.Select(item => new WorkerEnvironmentVariable(
                    item.ItemSpec,
                    item.GetMetadata("Value")))],
                [.. Clocks.Select(item => item.ItemSpec)],
                Network,
                Randomness,
                [.. RequiredImportModules.Select(item => item.ItemSpec)],
                ValidateDeploymentManifest)
            {
                ProgramPath = ProgramPath.Length == 0 ? null : Path.GetFullPath(ProgramPath),
                FileMounts = FileMounts,
            });
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK061: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }

    private static string RequiredMetadata(ITaskItem item, string name)
    {
        var value = item.GetMetadata(name);
        return string.IsNullOrWhiteSpace(value)
            ? throw new ArgumentException($"Worker item metadata '{name}' is required.")
            : value;
    }
}

public sealed class NetWasmWriteWitWorkerHostEntryTask : Microsoft.Build.Utilities.Task
{
    private readonly IWitWorkerHostEntryWriter _writer;

    public NetWasmWriteWitWorkerHostEntryTask() : this(new WitWorkerHostEntryWriter()) { }

    internal NetWasmWriteWitWorkerHostEntryTask(IWitWorkerHostEntryWriter writer)
    {
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
    }

    [Required] public string HostingJavaScriptRoot { get; set; } = string.Empty;
    [Required] public string OutputPath { get; set; } = string.Empty;
    public ITaskItem[] Arguments { get; set; } = [];
    public ITaskItem[] ApplicationImports { get; set; } = [];
    public ITaskItem[] EnvironmentVariables { get; set; } = [];
    public ITaskItem[] Clocks { get; set; } = [];
    [Required] public string Network { get; set; } = string.Empty;
    public bool Randomness { get; set; }

    public override bool Execute()
    {
        try
        {
            _writer.Write(new(
                Path.GetFullPath(HostingJavaScriptRoot),
                Path.GetFullPath(OutputPath),
                [.. Arguments.Select(item => item.ItemSpec)],
                [.. EnvironmentVariables.Select(item => new WorkerEnvironmentVariable(
                    item.ItemSpec,
                    item.GetMetadata("Value")))],
                [.. Clocks.Select(item => item.ItemSpec)],
                Network,
                Randomness,
                [.. ApplicationImports.Select(item => new NetWasmApplicationImport(
                    item.GetMetadata("Module"), item.GetMetadata("ArtifactPath"),
                    (string.IsNullOrEmpty(item.GetMetadata("Sha256"))
                        ? item.GetMetadata("FileHash") : item.GetMetadata("Sha256")).ToLowerInvariant()))]));
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK066: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }
}

public sealed class NetWasmWriteWitWorkerClientEntryTask : Microsoft.Build.Utilities.Task
{
    private readonly IWitWorkerClientWriter _writer;
    private readonly IBuildArtifactStore _artifacts;

    public NetWasmWriteWitWorkerClientEntryTask() : this(WitWorkerClientComposition.CreateWriter(), new BuildArtifactStore()) { }

    internal NetWasmWriteWitWorkerClientEntryTask(IWitWorkerClientWriter writer, IBuildArtifactStore artifacts)
    {
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
        _artifacts = artifacts ?? throw new ArgumentNullException(nameof(artifacts));
    }

    [Required] public string ContractPath { get; set; } = string.Empty;
    [Required] public string HostingJavaScriptRoot { get; set; } = string.Empty;
    [Required] public string WorkerFileName { get; set; } = string.Empty;
    [Required] public string BuildFingerprint { get; set; } = string.Empty;
    [Required] public string ManifestSha256 { get; set; } = string.Empty;
    [Required] public string OutputPath { get; set; } = string.Empty;
    [Required] public string DeclarationPath { get; set; } = string.Empty;

    public override bool Execute()
    {
        try
        {
            var source = _writer.Write(new(_artifacts.Read(Path.GetFullPath(ContractPath)),
                Path.GetFullPath(HostingJavaScriptRoot), WorkerFileName, BuildFingerprint, ManifestSha256));
            _artifacts.Write(Path.GetFullPath(OutputPath), source.JavaScript);
            _artifacts.Write(Path.GetFullPath(DeclarationPath), source.Declaration);
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK069: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }
}

public sealed class NetWasmWriteWorkerClientEntryTask : Microsoft.Build.Utilities.Task
{
    private readonly IWorkerEntryWriter _writer;
    private readonly IPageHostFileSelector _files;

    public NetWasmWriteWorkerClientEntryTask() : this(new WorkerEntryWriter(), new PageHostFileSelector()) { }

    internal NetWasmWriteWorkerClientEntryTask(IWorkerEntryWriter writer, IPageHostFileSelector files)
    {
        _writer = writer ?? throw new ArgumentNullException(nameof(writer));
        _files = files ?? throw new ArgumentNullException(nameof(files));
    }

    [Required] public string HostingJavaScriptRoot { get; set; } = string.Empty;
    [Required] public string WorkerFileName { get; set; } = string.Empty;
    [Required] public string BuildFingerprint { get; set; } = string.Empty;
    [Required] public string ManifestSha256 { get; set; } = string.Empty;
    [Required] public string OutputPath { get; set; } = string.Empty;
    [Required] public string DeclarationPath { get; set; } = string.Empty;
    [Required] public ITaskItem[] Exports { get; set; } = [];
    public ITaskItem[] RequiredImportModules { get; set; } = [];
    // Of a hot-reload build, whose edits replace the site's files under the page.
    public bool OpensLatestBuild { get; set; }
    // The published files (RelativePath, Role and Sha256), for a generated host, which the client lists its files for.
    public ITaskItem[] PublishedFiles { get; set; } = [];
    // Whether the program of a generated host uses files, which the page then mounts.
    public bool FileMounts { get; set; }

    public override bool Execute()
    {
        try
        {
            var exports = JavaScriptExportItems.Read(Exports);
            _writer.WriteClient(new(
                Path.GetFullPath(HostingJavaScriptRoot),
                WorkerFileName,
                BuildFingerprint,
                ManifestSha256,
                Path.GetFullPath(OutputPath),
                Path.GetFullPath(DeclarationPath),
                exports)
            {
                // The host that serves any program takes the page's file mounts for each one that links a file system
                // interface (#142). A generated host knows whether its program does more than read its own files.
                FileMounts = PublishedFiles.Length == 0
                    ? RequiredImportModules.Any(item => item.ItemSpec.StartsWith("wasi:filesystem/", StringComparison.Ordinal))
                    : FileMounts,
                HostFiles = PublishedFiles.Length == 0 ? null : _files.Select(PublishedFiles),
                OpensLatestBuild = OpensLatestBuild,
            });
            return true;
        }
        catch (JavaScriptExportRealmException exception)
        {
            Log.LogError($"NWSDK081: {exception.Message}");
            return false;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK062: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }
}
