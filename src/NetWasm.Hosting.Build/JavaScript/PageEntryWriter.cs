// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using NetWasm.Hosting.Build;

namespace NetWasm.Hosting.Build.JavaScript;

public sealed record PageHostEntryRequest(
    string HostingJavaScriptRoot,
    string OutputPath,
    ImmutableArray<BrowserJavaScriptModule> Modules,
    ImmutableArray<string> Arguments,
    ImmutableArray<WorkerEnvironmentVariable> Environment,
    ImmutableArray<string> Clocks,
    string Network,
    bool Randomness,
    ImmutableArray<string> RequiredImportModules,
    bool ValidateDeploymentManifest,
    PageHostPlatform Platform = PageHostPlatform.Browser)
{
    /// <summary>
    /// The JavaScript module generated for this program, which its host is then built around; null for the host that
    /// serves any program.
    /// </summary>
    public string? ProgramPath { get; init; }

    /// <summary>Whether the program of a generated host uses files, which JavaScript may then mount.</summary>
    public bool FileMounts { get; init; }

    /// <summary>Whether the program is split. The caller of its custom host then loads the pieces.</summary>
    public bool LazyPieces { get; init; }
}

/// <summary>
/// Where a page host runs: a browser page, Node.js code that imports it, or wherever its caller loads the module. A command
/// host runs a program's Main in a browser page or worker.
/// </summary>
public enum PageHostPlatform
{
    Browser,
    Node,
    Custom,
    Command,
    Local,
}

public sealed record PageModuleRequest(
    string PageFileName,
    string BuildFingerprint,
    string ManifestSha256,
    string OutputPath,
    string DeclarationPath,
    ImmutableArray<WorkerJavaScriptExport> Exports)
{
    /// <summary>Whether the page host has file mounts (#142) to re-export: it links wasi:filesystem.</summary>
    public bool FileMounts { get; init; }

    /// <summary>
    /// The files a browser page starts downloading as soon as the module loads, or null for Node.js code, which
    /// imports the page bundle statically.
    /// </summary>
    public PageStartupLoad? StartupLoad { get; init; }

    /// <summary>
    /// The files of a generated host, which the module lists for it; null for the host that reads them from
    /// <c>deployment.json</c>.
    /// </summary>
    public ImmutableArray<PageHostFile>? HostFiles { get; init; }

    /// <summary>
    /// Whether it opens the build its site has then, as <c>startup.json</c> says, and not the one it was written with.
    /// </summary>
    public bool OpensLatestBuild { get; init; }
}

/// <summary>
/// A published file of a generated host: its name, its kind (program, type-names, stack-trace-names, time-zones or
/// lazy-piece), its digest, and its length in bytes. The host reads all but the lazy pieces at startup.
/// </summary>
public sealed record PageHostFile(string Name, string Kind, string Sha256, long Size)
{
    /// <summary>The kind of a part of the program that loads when the program first needs it.</summary>
    public const string LazyPiece = "lazy-piece";
}

/// <summary>
/// What a browser page's module downloads in one round trip before the runtime starts: the runtime's module files
/// (preloaded beside the page bundle) and the deployment files the runtime fetches at every startup (prefetched,
/// beside <c>deployment.json</c>), each a URL relative to the module.
/// </summary>
public sealed record PageStartupLoad(ImmutableArray<string> RuntimeModules, ImmutableArray<string> DeploymentFiles);

public interface IPageEntryWriter
{
    /// <summary>Writes the page host entry that is bundled into the deployment.</summary>
    void WriteHost(PageHostEntryRequest request);

    /// <summary>Writes the typed <c>open()</c> module that opens one published deployment.</summary>
    void WriteModule(PageModuleRequest request);
}

public sealed partial class PageEntryWriter : IPageEntryWriter
{
    private readonly IJavaScriptAppDeclarationWriter _declarations;
    private readonly IJavaScriptExportValidator _validator;
    private readonly IPageHostSourceWriter _hosts;
    private readonly IPageModuleBuildWriter _builds;

    public PageEntryWriter()
        : this(
            new JavaScriptAppDeclarationWriter(new PageJavaScriptExportDeclarer(new PageJavaScriptExportParameterNamer())),
            new JavaScriptExportValidator(
                JavaScriptExportReservedNames.Page,
                new PageUnsupportedJavaScriptExportDescriber()),
            new PageHostSourceWriter(
                new GeneralPageHostWriter(),
                new PlatformHostSourceWriter(new Dictionary<PageHostPlatform, IPageHostSourceWriter>
                {
                    [PageHostPlatform.Browser] = new GeneratedPageHostWriter("host-page-browser.mjs"),
                    [PageHostPlatform.Node] = new GeneratedPageHostWriter("host-page-node.mjs"),
                    [PageHostPlatform.Custom] = new CustomHostSourceWriter(),
                    [PageHostPlatform.Command] = new CommandHostSourceWriter(),
                    [PageHostPlatform.Local] = new LocalHostSourceWriter(),
                })),
            new PageModuleBuildWriter(new ManifestPageBuildWriter(), new ListedPageBuildWriter(new HostFileListWriter()),
                new LatestPageBuildWriter("startup"), new LatestPageBuildWriter("files")))
    {
    }

    internal PageEntryWriter(
        IJavaScriptAppDeclarationWriter declarations,
        IJavaScriptExportValidator validator,
        IPageHostSourceWriter hosts,
        IPageModuleBuildWriter builds)
    {
        _declarations = declarations ?? throw new ArgumentNullException(nameof(declarations));
        _validator = validator ?? throw new ArgumentNullException(nameof(validator));
        _hosts = hosts ?? throw new ArgumentNullException(nameof(hosts));
        _builds = builds ?? throw new ArgumentNullException(nameof(builds));
    }

    public void WriteHost(PageHostEntryRequest request)
    {
        ValidateHost(request);
        Write(request.OutputPath, _hosts.Write(request));
    }

    public void WriteModule(PageModuleRequest request)
    {
        ValidateModule(request);
        var exports = request.Exports.OrderBy(export => export.Name, StringComparer.Ordinal).ToArray();
        var page = Json("./" + request.PageFileName);
        var source = new StringBuilder();
        if (request.StartupLoad is null)
        {
            source.Append("import { openPage } from ").Append(page).AppendLine(";");
            if (request.FileMounts)
            {
                source.Append("export { mount, sync, unmount } from ").Append(page).AppendLine(";");
            }
            source.AppendLine();
        }
        var build = _builds.Write(request);
        source.Append(build.Source);
        source.Append("const exports = Object.freeze(")
            .Append(JsonSerializer.Serialize([.. exports.Select(export => export.Name)], HostingBuildJsonContext.Default.StringArray)).AppendLine(");");
        if (request.StartupLoad is null)
        {
            source.AppendLine("export function open(options) {");
            source.Append("  return ").Append(Read(build, $"openPage(Object.freeze({{ exports, options, {build.Name} }}))")).AppendLine(";");
            source.AppendLine("}");
        }
        else
        {
            AppendStartupLoad(source, "./" + request.PageFileName, request.StartupLoad.RuntimeModules, build, request.FileMounts);
        }
        Write(request.OutputPath, source.ToString());
        Write(request.DeclarationPath, Declaration(exports, request.FileMounts));
    }

    // The module imports the page bundle when it loads instead of statically, so its own code runs at once and
    // starts every startup download together: the bundle and the runtime modules it imports (modulepreload links,
    // which a static import chain would discover one level at a time), and the deployment files the runtime fetches
    // next, which open() hands to the runtime to verify and use.
    private static void AppendStartupLoad(
        StringBuilder source,
        string page,
        ImmutableArray<string> runtimeModules,
        PageModuleBuild build,
        bool fileMounts)
    {
        source.Append("const page = import(").Append(Json(page)).AppendLine(");");
        source.AppendLine("page.catch(() => {});");
        source.AppendLine("if (typeof document !== \"undefined\" && document.head !== null) {");
        source.Append("  for (const path of ").Append(JsonArray([page, .. runtimeModules])).AppendLine(") {");
        source.AppendLine("    const link = document.createElement(\"link\");");
        source.AppendLine("    link.rel = \"modulepreload\";");
        source.AppendLine("    link.href = new URL(path, import.meta.url).href;");
        source.AppendLine("    document.head.append(link);");
        source.AppendLine("  }");
        source.AppendLine("}");
        source.AppendLine("const prefetched = new Map();");
        source.Append("for (const path of ").Append(JsonArray([.. build.Downloads])).AppendLine(") {");
        source.AppendLine("  const url = new URL(path, import.meta.url).href;");
        source.AppendLine("  const response = fetch(url);");
        source.AppendLine("  response.catch(() => {});");
        source.AppendLine("  prefetched.set(url, response);");
        source.AppendLine("}");
        if (fileMounts)
        {
            // Nothing is mounted before the bundle has loaded, since mounting waits for it.
            source.AppendLine("let loaded = null;");
            source.AppendLine("page.then(module => { loaded = module; }, () => {});");
            source.AppendLine("export async function mount(guestPath, source) {");
            source.AppendLine("  return (await page).mount(guestPath, source);");
            source.AppendLine("}");
            source.AppendLine("export async function sync(guestPath) {");
            source.AppendLine("  return (await page).sync(guestPath);");
            source.AppendLine("}");
            source.AppendLine("export function unmount(guestPath) {");
            source.AppendLine("  if (loaded === null) throw new TypeError(`'${guestPath}' is not mounted`);");
            source.AppendLine("  return loaded.unmount(guestPath);");
            source.AppendLine("}");
        }
        source.AppendLine("export function open(options) {");
        source.Append("  return page.then(({ openPage }) => ")
            .Append(Read(build, $"openPage(Object.freeze({{ exports, options, prefetched, {build.Name} }}))")).AppendLine(");");
        source.AppendLine("}");
    }

    private static string Read(PageModuleBuild build, string open) =>
        build.Reading is null ? open : $"{build.Reading}.then({build.Name} => {open})";

    private string Declaration(IEnumerable<WorkerJavaScriptExport> exports, bool fileMounts)
    {
        var source = new StringBuilder();
        source.Append(_declarations.Write(exports));
        source.AppendLine("export declare function open(options?: NetWasmPageOpenOptions): Promise<NetWasmPageModule>;");
        if (fileMounts) source.AppendLine(PageFileMountDeclarations.Text);
        return source.ToString();
    }

    private static void ValidateHost(PageHostEntryRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateAbsolutePaths(request.HostingJavaScriptRoot, request.OutputPath);
        if (request.Modules.IsDefault || request.Arguments.IsDefault || request.Environment.IsDefault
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
            throw new ArgumentException("Page host configuration is invalid.", nameof(request));
        }
        var names = new HashSet<string>(StringComparer.Ordinal);
        foreach (var module in request.Modules)
        {
            ArgumentNullException.ThrowIfNull(module);
            if (string.IsNullOrWhiteSpace(module.Module) || module.Module == "netwasm.host.v1"
                || module.Module.StartsWith("wasi:", StringComparison.Ordinal)
                || module.Module.StartsWith("netwasm:platform/", StringComparison.Ordinal)
                || !names.Add(module.Module))
            {
                throw new ArgumentException($"Page JavaScript module '{module.Module}' is reserved or repeated.", nameof(request));
            }
            ValidateAbsolutePaths(module.SourcePath);
        }
    }

    private void ValidateModule(PageModuleRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        ValidateAbsolutePaths(request.OutputPath, request.DeclarationPath);
        if (string.IsNullOrWhiteSpace(request.PageFileName)
            || Path.GetFileName(request.PageFileName) != request.PageFileName
            || !DigestPattern().IsMatch(request.BuildFingerprint)
            || !DigestPattern().IsMatch(request.ManifestSha256)
            || request.Exports.IsDefaultOrEmpty
            || request.HostFiles is { } files && files.Count(file => file.Kind == "program") != 1
            || request.StartupLoad is { } load && (!IsRelativeUrlList(load.RuntimeModules)
                || !IsRelativeUrlList(load.DeploymentFiles)
                || load.DeploymentFiles.Contains(DeploymentFileNames.Manifest, StringComparer.Ordinal)))
        {
            throw new ArgumentException("Page module publication contract is invalid.", nameof(request));
        }
        _validator.Validate(request.Exports);
    }

    // Distinct URLs relative to the module: a file name, or ./ or ../ segments and a path.
    private static bool IsRelativeUrlList(ImmutableArray<string> values) =>
        !values.IsDefault
        && values.All(value => RelativeUrlPattern().IsMatch(value))
        && values.Distinct(StringComparer.Ordinal).Count() == values.Length;

    private static void ValidateAbsolutePaths(params string[] paths)
    {
        if (paths.Any(path => string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)))
        {
            throw new ArgumentException("Page publication paths must be absolute.");
        }
    }

    private static string Json(string value) => JsonSerializer.Serialize(value, HostingBuildJsonContext.Default.String);

    private static string JsonArray(string[] values) =>
        JsonSerializer.Serialize(values, HostingBuildJsonContext.Default.StringArray);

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

    [GeneratedRegex("^(\\./|(\\.\\./)+)?[A-Za-z0-9_][A-Za-z0-9_.-]*(/[A-Za-z0-9_][A-Za-z0-9_.-]*)*$", RegexOptions.CultureInvariant)]
    private static partial Regex RelativeUrlPattern();
}
