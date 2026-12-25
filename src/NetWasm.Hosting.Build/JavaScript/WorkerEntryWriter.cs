// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text;
using System.Text.RegularExpressions;
using NetWasm.Hosting.Build;

namespace NetWasm.Hosting.Build.JavaScript;

public sealed record WorkerJavaScriptImport(
    string Module,
    string SourcePath,
    ImmutableArray<string> Functions)
{
    // An import module: the final module calls any of its functions directly,
    // so the worker binds every function it exports.
    public bool BindsModule { get; init; }
}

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
    ImmutableArray<WorkerJavaScriptImport> Imports,
    ImmutableArray<string> Arguments,
    ImmutableArray<WorkerEnvironmentVariable> Environment,
    ImmutableArray<string> Clocks,
    string Network,
    bool Randomness,
    ImmutableArray<string> RequiredImportModules,
    bool ValidateDeploymentManifest)
{
    /// <summary>
    /// The JavaScript module generated for this program, which its host is then built around; null for the host that
    /// serves any program.
    /// </summary>
    public string? ProgramPath { get; init; }

    /// <summary>Whether the program of a generated host uses files, which the page may then mount.</summary>
    public bool FileMounts { get; init; }
}

public sealed record WorkerClientEntryRequest(
    string HostingJavaScriptRoot,
    string WorkerFileName,
    string BuildFingerprint,
    string ManifestSha256,
    string OutputPath,
    string DeclarationPath,
    ImmutableArray<WorkerJavaScriptExport> Exports)
{
    /// <summary>Whether the worker has file mounts (#142) the client exports.</summary>
    public bool FileMounts { get; init; }

    /// <summary>
    /// Whether it opens the build its site has then, as <c>startup.json</c> says, and not the one it was written with.
    /// </summary>
    public bool OpensLatestBuild { get; init; }

    /// <summary>
    /// The files of a generated host, which the client lists for it; null for the host that reads them from
    /// <c>deployment.json</c>.
    /// </summary>
    public ImmutableArray<PageHostFile>? HostFiles { get; init; }
}

public interface IWorkerEntryWriter
{
    void WriteHost(WorkerHostEntryRequest request);
    void WriteClient(WorkerClientEntryRequest request);
}

public sealed partial class WorkerEntryWriter : IWorkerEntryWriter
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
            new WorkerHostSourceWriter(new GeneralWorkerHostWriter(), new GeneratedWorkerHostWriter()),
            new WorkerClientSourceWriter(
                new GeneralWorkerClientWriter(new WorkerJavaScriptExportParameterNamer(),
                    new WorkerStartupWriter(new PinnedWorkerStartupWriter(), new LatestWorkerStartupWriter())),
                new GeneratedWorkerClientWriter(
                    new WorkerFactoryWriter(new ListedWorkerFactoryWriter(new HostFileListWriter()), new LatestWorkerFactoryWriter()))))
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
        ValidateAbsolutePaths(request.HostingJavaScriptRoot, request.OutputPath);
        if (request.Imports.IsDefault || request.Arguments.IsDefault || request.Environment.IsDefault
            || request.RequiredImportModules.IsDefault
            || request.Clocks.IsDefault || request.Network is not ("allowAll" or "denyAll")
            || request.Arguments.Any(argument => argument.Contains('\0'))
            || request.Environment.Any(variable => string.IsNullOrWhiteSpace(variable.Name)
                || variable.Name.Contains('\0') || variable.Value.Contains('\0'))
            || request.Environment.Select(variable => variable.Name).Distinct(StringComparer.Ordinal).Count()
                != request.Environment.Length
            || request.Clocks.Any(clock => clock is not ("wall" or "monotonic"))
            || request.Clocks.Distinct(StringComparer.Ordinal).Count() != request.Clocks.Length)
        {
            throw new ArgumentException("Worker host configuration is invalid.", nameof(request));
        }
        var modules = new HashSet<string>(StringComparer.Ordinal);
        foreach (var binding in request.Imports)
        {
            ArgumentNullException.ThrowIfNull(binding);
            ValidateApplicationModule(binding.Module);
            ValidateAbsolutePaths(binding.SourcePath);
            if (!modules.Add(binding.Module) || binding.Functions.IsDefault
                || binding.Functions.IsEmpty && !binding.BindsModule
                || binding.Functions.Any(string.IsNullOrWhiteSpace)
                || binding.Functions.Distinct(StringComparer.Ordinal).Count() != binding.Functions.Length)
            {
                throw new ArgumentException("Worker JavaScript imports are invalid.", nameof(request));
            }
        }
    }

    private void ValidateClient(WorkerClientEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateAbsolutePaths(request.HostingJavaScriptRoot, request.OutputPath, request.DeclarationPath);
        if (Path.GetFileName(request.WorkerFileName) != request.WorkerFileName
            || string.IsNullOrWhiteSpace(request.WorkerFileName)
            || !DigestPattern().IsMatch(request.BuildFingerprint)
            || !DigestPattern().IsMatch(request.ManifestSha256)
            || request.Exports.IsDefaultOrEmpty
            || request.HostFiles is { } files && files.Count(file => file.Kind == "program") != 1)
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

    [GeneratedRegex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant)]
    private static partial Regex DigestPattern();
}
