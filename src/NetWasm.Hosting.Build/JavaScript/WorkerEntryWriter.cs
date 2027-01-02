// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text;
using NetWasm.Hosting.Build;

namespace NetWasm.Hosting.Build.JavaScript;

public sealed record WorkerJavaScriptExport(
    string Name,
    ImmutableArray<string> Parameters,
    string Result,
    string? AsyncReturn)
{
    /// <summary>The managed parameter names; generated clients fall back to <c>argument{index}</c>.</summary>
    public ImmutableArray<string> ParameterNames { get; init; } = [];

    /// <summary>Parameters declared non-nullable, which TypeScript types without <c>| null</c>.</summary>
    public ImmutableArray<bool> NonNullableParameters { get; init; } = [];

    /// <summary>Whether the result is declared non-nullable.</summary>
    public bool NonNullableResult { get; init; }

    public bool IsNullableParameter(int index) =>
        index >= NonNullableParameters.Length || !NonNullableParameters[index];
}

public sealed record WorkerEnvironmentVariable(string Name, string Value);

public sealed record WorkerHostEntryRequest(
    string HostingJavaScriptRoot,
    string OutputPath,
    ImmutableArray<BrowserJavaScriptModule> Modules,
    ImmutableArray<string> Arguments,
    ImmutableArray<WorkerEnvironmentVariable> Environment,
    string ProgramPath)
{
    /// <summary>Whether the program of a generated host uses files, which the page may then mount.</summary>
    public bool FileMounts { get; init; }

    /// <summary>Whether it is the host of a hot-reload build, whose program takes edits while it runs.</summary>
    public bool HotReload { get; init; }

    /// <summary>Whether the build publishes the stack traces' names, which its host then reads.</summary>
    public bool StackTraceNames { get; init; }

    /// <summary>What reads the type names the build publishes, or null when it publishes none.</summary>
    public TypeNameReader? TypeNames { get; init; }
}

public sealed record WorkerClientEntryRequest(
    string HostingJavaScriptRoot,
    string WorkerFileName,
    string OutputPath,
    string DeclarationPath,
    ImmutableArray<WorkerJavaScriptExport> Exports,
    ImmutableArray<PageHostFile> HostFiles)
{
    /// <summary>Whether the worker has file mounts (#142) the client exports.</summary>
    public bool FileMounts { get; init; }

    /// <summary>
    /// Whether it opens the build its site has then, as <c>startup.json</c> says, and not the one it was written with.
    /// </summary>
    public bool OpensLatestBuild { get; init; }
}

public interface IWorkerEntryWriter
{
    void WriteHost(WorkerHostEntryRequest request);
    void WriteClient(WorkerClientEntryRequest request);
}

public sealed class WorkerEntryWriter : IWorkerEntryWriter
{
    private readonly IJavaScriptExportDeclarer _exports;
    private readonly IJavaScriptExportValidator _validator;
    private readonly IWorkerHostSourceWriter _hosts;
    private readonly IWorkerClientSourceWriter _clients;

    public WorkerEntryWriter()
        : this(
            new WorkerJavaScriptExportDeclarer(new WorkerJavaScriptExportParameterNamer()),
            new JavaScriptExportValidator(
                JavaScriptExportReservedNames.Worker,
                new WorkerUnsupportedJavaScriptExportDescriber()),
            new WorkerHostSourceWriter(
                new GeneratedWorkerHostWriter("host-worker-browser.mjs"),
                new GeneratedWorkerHostWriter("host-worker-hot-reload.mjs")),
            new GeneratedWorkerClientWriter(
                new WorkerFactoryWriter(new ListedWorkerFactoryWriter(new HostFileListWriter()), new LatestWorkerFactoryWriter())))
    {
    }

    internal WorkerEntryWriter(
        IJavaScriptExportDeclarer exports,
        IJavaScriptExportValidator validator,
        IWorkerHostSourceWriter hosts,
        IWorkerClientSourceWriter clients)
    {
        _exports = exports ?? throw new ArgumentNullException(nameof(exports));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _hosts = hosts ?? throw new ArgumentNullException(nameof(hosts));
        _clients = clients ?? throw new ArgumentNullException(nameof(clients));
    }

    public void WriteHost(WorkerHostEntryRequest request)
    {
        ValidateHost(request);
        Write(request.OutputPath, _hosts.Write(request));
    }

    public void WriteClient(WorkerClientEntryRequest request)
    {
        ValidateClient(request);
        Write(request.OutputPath, _clients.Write(request));
        Write(request.DeclarationPath, Declaration(
            request.Exports.OrderBy(export => export.Name, StringComparer.Ordinal), request.FileMounts));
    }

    private string Declaration(IEnumerable<WorkerJavaScriptExport> exports, bool fileMounts)
    {
        var source = new StringBuilder();
        source.AppendLine("export interface NetWasmWorkerCallOptions {");
        source.AppendLine("  signal?: AbortSignal;");
        source.AppendLine("}");
        source.AppendLine("export interface NetWasmWorkerClient {");
        foreach (var export in exports) source.Append("  ").AppendLine(_exports.Declare(export));
        source.AppendLine("  dispose(): Promise<void>;");
        source.AppendLine("  terminate(): void;");
        source.AppendLine("}");
        source.AppendLine("export interface NetWasmWorkerStartupOptions { environment?: Record<string, string>; stdout?: (line: string) => void; stderr?: (line: string) => void; onNotification?: (value: { operation: string; arguments: unknown[] }) => void | Promise<void>; }");
        source.AppendLine("export declare function createWorker(options?: NetWasmWorkerStartupOptions): Promise<NetWasmWorkerClient>;");
        if (fileMounts) WorkerClientFileMounts.AppendDeclarations(source);
        return source.ToString();
    }

    private static void ValidateHost(WorkerHostEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateAbsolutePaths(request.HostingJavaScriptRoot, request.OutputPath, request.ProgramPath);
        if (request.Modules.IsDefault || request.Arguments.IsDefault || request.Environment.IsDefault
            || request.Arguments.Any(argument => argument.Contains('\0'))
            || request.Environment.Any(variable => string.IsNullOrWhiteSpace(variable.Name)
                || variable.Name.Contains('\0') || variable.Value.Contains('\0'))
            || request.Environment.Select(variable => variable.Name).Distinct(StringComparer.Ordinal).Count()
                != request.Environment.Length)
        {
            throw new ArgumentException("Worker host configuration is invalid.", nameof(request));
        }
        var modules = new HashSet<string>(StringComparer.Ordinal);
        foreach (var binding in request.Modules)
        {
            ArgumentNullException.ThrowIfNull(binding);
            ValidateApplicationModule(binding.Module);
            ValidateAbsolutePaths(binding.SourcePath);
            if (!modules.Add(binding.Module))
            {
                throw new ArgumentException("Worker JavaScript modules are repeated.", nameof(request));
            }
        }
    }

    private void ValidateClient(WorkerClientEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateAbsolutePaths(request.HostingJavaScriptRoot, request.OutputPath, request.DeclarationPath);
        if (Path.GetFileName(request.WorkerFileName) != request.WorkerFileName
            || string.IsNullOrWhiteSpace(request.WorkerFileName)
            || request.Exports.IsDefaultOrEmpty
            || request.HostFiles.IsDefault || request.HostFiles.Count(file => file.Kind == "program") != 1)
        {
            throw new ArgumentException("Worker client publication contract is invalid.", nameof(request));
        }
        _validator.Validate(request.Exports);
    }

    private static void ValidateApplicationModule(string module)
    {
        if (string.IsNullOrWhiteSpace(module) || module == "netwasm.host.v1"
            || module.StartsWith("wasi:", StringComparison.Ordinal)
            || module.StartsWith("netwasm:platform/", StringComparison.Ordinal))
        {
            throw new InvalidTaskInputException("Worker JavaScript import module is reserved.");
        }
    }

    private static void ValidateAbsolutePaths(params string[] paths)
    {
        if (paths.Any(path => string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)))
        {
            throw new ArgumentException("Worker publication paths must be absolute.");
        }
    }

    private static void Write(string path, string source)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(
            path,
            source.ReplaceLineEndings("\n"),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
}
