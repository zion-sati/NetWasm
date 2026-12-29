// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Text;
using System.Text.Json;
using NetWasm.Hosting.Build;

namespace NetWasm.Hosting.Build.JavaScript;

public sealed record PageHostEntryRequest(
    string HostingJavaScriptRoot,
    string OutputPath,
    ImmutableArray<BrowserJavaScriptModule> Modules,
    ImmutableArray<string> Arguments,
    ImmutableArray<WorkerEnvironmentVariable> Environment,
    string ProgramPath,
    PageHostPlatform Platform = PageHostPlatform.Browser)
{
    /// <summary>Whether the program of a generated host uses files, which JavaScript may then mount.</summary>
    public bool FileMounts { get; init; }

    /// <summary>Whether the program is split. The caller of its custom host then loads the pieces.</summary>
    public bool LazyPieces { get; init; }

    /// <summary>Whether the build publishes the stack traces' names, which its host then reads.</summary>
    public bool StackTraceNames { get; init; }

    /// <summary>What reads the type names the build publishes, or null when it publishes none.</summary>
    public TypeNameReader? TypeNames { get; init; }
}

/// <summary>
/// Where a page host runs: a browser page, Node.js code that imports it, or wherever its caller loads the module. A command
/// host runs a program's Main in a browser page or worker.
/// </summary>
public enum PageHostPlatform
{
    Browser,
    /// <summary>A browser page of a hot-reload build, whose program takes edits while it runs.</summary>
    BrowserHotReload,
    Node,
    Custom,
    Command,
    Local,
}

public sealed record PageModuleRequest(
    string PageFileName,
    string OutputPath,
    string DeclarationPath,
    ImmutableArray<WorkerJavaScriptExport> Exports,
    ImmutableArray<PageHostFile> HostFiles)
{
    /// <summary>Whether the page host has file mounts (#142) to re-export: it links wasi:filesystem.</summary>
    public bool FileMounts { get; init; }

    /// <summary>
    /// Whether the module starts downloading the page bundle and the program's files as soon as it loads, as a browser
    /// page's does; Node.js code imports the bundle statically.
    /// </summary>
    public bool StartsDownloads { get; init; }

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

public interface IPageEntryWriter
{
    /// <summary>Writes the page host entry that is bundled into the deployment.</summary>
    void WriteHost(PageHostEntryRequest request);

    /// <summary>Writes the typed <c>open()</c> module that opens one published deployment.</summary>
    void WriteModule(PageModuleRequest request);
}

public sealed class PageEntryWriter : IPageEntryWriter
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
            new PlatformHostSourceWriter(new Dictionary<PageHostPlatform, IPageHostSourceWriter>
            {
                [PageHostPlatform.Browser] = new GeneratedPageHostWriter("host-page-browser.mjs", loadsMounting: true),
                [PageHostPlatform.BrowserHotReload] = new GeneratedPageHostWriter("host-page-hot-reload.mjs", loadsMounting: true),
                [PageHostPlatform.Node] = new GeneratedPageHostWriter("host-page-node.mjs", loadsMounting: false),
                [PageHostPlatform.Custom] = new CustomHostSourceWriter(),
                [PageHostPlatform.Command] = new CommandHostSourceWriter(),
                [PageHostPlatform.Local] = new LocalHostSourceWriter(),
            }),
            new PageModuleBuildWriter(new ListedPageBuildWriter(new HostFileListWriter()), new LatestPageBuildWriter()))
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
        if (!request.StartsDownloads)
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
        if (!request.StartsDownloads)
        {
            source.AppendLine("export function open(options) {");
            source.Append("  return ").Append(Read(build, $"openPage(Object.freeze({{ exports, options, {build.Name} }}))")).AppendLine(";");
            source.AppendLine("}");
        }
        else
        {
            AppendDownloads(source, "./" + request.PageFileName, build, request.FileMounts);
        }
        Write(request.OutputPath, source.ToString());
        Write(request.DeclarationPath, Declaration(exports, request.FileMounts));
    }

    // The module imports the page bundle when it loads instead of statically, so its own code runs at once and
    // starts every startup download together: the bundle, and the files the host reads next, which the browser verifies and
    // open() hands to it. No link preloads the bundle too: with one, WebKit runs the old bundle after a reload, whatever the
    // server says of caching, and an old host cannot start a new module.
    private static void AppendDownloads(
        StringBuilder source,
        string page,
        PageModuleBuild build,
        bool fileMounts)
    {
        source.Append("const page = import(").Append(Json(page)).AppendLine(");");
        source.AppendLine("page.catch(() => {});");
        // The browser checks each file against its digest, which it takes in base64. The host relies on that for what is in
        // `checked`, so a request without the digest must not go there.
        source.AppendLine("const checked = new Map();");
        source.Append("for (const [path, sha256] of [")
            .AppendJoin(", ", build.Downloads.Select(file => $"[{Json(file.Name)}, {Json(file.Sha256)}]")).AppendLine("]) {");
        source.AppendLine("  const url = new URL(path, import.meta.url).href;");
        source.AppendLine("  const digest = sha256.replace(/../g, digits => String.fromCharCode(parseInt(digits, 16)));");
        source.AppendLine("  const response = fetch(url, { integrity: \"sha256-\" + btoa(digest) });");
        source.AppendLine("  response.catch(() => {});");
        source.AppendLine("  checked.set(url, response);");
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
            .Append(Read(build, $"openPage(Object.freeze({{ exports, options, checked, {build.Name} }}))")).AppendLine(");");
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
        ValidateAbsolutePaths(request.HostingJavaScriptRoot, request.OutputPath, request.ProgramPath);
        if (request.Modules.IsDefault || request.Arguments.IsDefault || request.Environment.IsDefault
            || request.Arguments.Any(argument => argument.Contains('\0'))
            || request.Environment.Any(variable => string.IsNullOrWhiteSpace(variable.Name)
                || variable.Name.Contains('\0') || variable.Value.Contains('\0'))
            || request.Environment.Select(variable => variable.Name).Distinct(StringComparer.Ordinal).Count()
                != request.Environment.Length)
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
            || request.Exports.IsDefaultOrEmpty
            || request.HostFiles.IsDefault || request.HostFiles.Count(file => file.Kind == "program") != 1)
        {
            throw new ArgumentException("Page module publication contract is invalid.", nameof(request));
        }
        _validator.Validate(request.Exports);
    }

    private static void ValidateAbsolutePaths(params string[] paths)
    {
        if (paths.Any(path => string.IsNullOrWhiteSpace(path) || !Path.IsPathFullyQualified(path)))
        {
            throw new ArgumentException("Page publication paths must be absolute.");
        }
    }

    private static string Json(string value) => JsonSerializer.Serialize(value, HostingBuildJsonContext.Default.String);

    private static void Write(string path, string source)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(
            path,
            source.ReplaceLineEndings("\n"),
            new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }
}
