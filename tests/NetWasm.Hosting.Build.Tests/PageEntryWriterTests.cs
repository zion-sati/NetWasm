// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.Tests;

public sealed partial class PageEntryWriterTests
{
    private static readonly ImmutableArray<WorkerJavaScriptExport> Exports =
    [
        new("Add", ["i32", "i32"], "i32", null),
        new("FetchTitle", ["string"], "string", "task"),
        new("Read", [], "i64", "value-task"),
        new("Echo", ["bytes", "char"], "bytes", null),
        new("Reset", [], "void", null),
        new("Scale", ["i8[]", "i16[]", "u16[]", "i32[]", "u32[]"], "f64[]", null),
        new("Widen", ["i64[]", "u64[]", "f32[]"], "f64[]", "task"),
    ];

    private static readonly ImmutableArray<PageHostFile> Files = [new("App.wasm", "program", "aa", 1)];

    // A JSObject stays in the page realm, so only the page host can publish it.
    private static readonly WorkerJavaScriptExport PageOnlyExport = new("Wrap", ["object"], "object", null)
    {
        ParameterNames = ["element"],
    };

    // DateTime and DateTimeOffset cross as a JavaScript Date, and nullables as T | null.
    [Fact]
    public void DeclaresDatesAndNullablesAsJavaScriptValues()
    {
        using var directory = TemporaryDirectory.Create();
        var declaration = Path.Combine(directory.Path, "Dates.d.mts");

        new PageEntryWriter().WriteModule(new(
            "netwasm.page.mjs", Path.Combine(directory.Path, "Dates.mjs"),
            declaration, [new("Shift", ["date", "i32"], "date", null), new("Later", ["date"], "date", "task"),
                new("Maybe", ["i32?", "date?"], "i64?", null),
                new("Values", ["any", "error", "string[]", "object[]"], "any[]", null)], Files));

        var types = File.ReadAllText(declaration);
        Assert.Contains("  \"Shift\"(argument0: Date, argument1: number): Date;", types, StringComparison.Ordinal);
        Assert.Contains("  \"Later\"(argument0: Date, options?: NetWasmCallOptions): Promise<Date>;", types,
            StringComparison.Ordinal);
        // A nullable scalar or date is the value or null.
        Assert.Contains("  \"Maybe\"(argument0: number | null, argument1: Date | null): bigint | null;", types,
            StringComparison.Ordinal);
        // An object is any value; an exception an Error; arrays hold their elements or null.
        Assert.Contains("  \"Values\"(argument0: unknown, argument1: Error | null, argument2: (string | null)[] | null, "
            + "argument3: (object | null)[] | null): unknown[] | null;", types, StringComparison.Ordinal);
    }

    // A page that links a file system interface re-exports its file mounts (#142); others carry none.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ReExportsFileMountsOnlyForAPageThatUsesFiles(bool fileMounts)
    {
        using var directory = TemporaryDirectory.Create();
        var output = Path.Combine(directory.Path, "Files.mjs");
        var declaration = Path.Combine(directory.Path, "Files.d.mts");

        new PageEntryWriter().WriteModule(new(
            "netwasm.page.mjs", output, declaration,
            [new("Run", [], "i32", null)], Files)
        {
            FileMounts = fileMounts,
        });

        Assert.Equal(fileMounts, File.ReadAllText(output).Contains(
            "export { mount, sync, unmount } from \"./netwasm.page.mjs\";", StringComparison.Ordinal));
        Assert.Equal(fileMounts, File.ReadAllText(declaration).Contains(
            "export declare function mount(guestPath: string, source: NetWasmMountSource): Promise<void>;",
            StringComparison.Ordinal));
    }

    [Fact]
    public void WritesATypedOpenModuleForOneBuild()
    {
        using var directory = TemporaryDirectory.Create();
        var output = Path.Combine(directory.Path, "Calculator.mjs");
        var declaration = Path.Combine(directory.Path, "Calculator.d.mts");

        new PageEntryWriter().WriteModule(new(
            "netwasm.page.mjs", output, declaration,
            [.. Exports, PageOnlyExport], Files));

        var source = File.ReadAllText(output);
        Assert.StartsWith("import { openPage } from \"./netwasm.page.mjs\";\n", source, StringComparison.Ordinal);
        Assert.Contains("const exports = Object.freeze([\"Add\",\"Echo\",\"FetchTitle\",\"Read\",\"Reset\",\"Scale\",\"Widen\",\"Wrap\"]);", source,
            StringComparison.Ordinal);
        Assert.Contains("return openPage(Object.freeze({ exports, options, files }));", source, StringComparison.Ordinal);
        var types = File.ReadAllText(declaration);
        Assert.Contains("  \"Add\"(argument0: number, argument1: number): number;", types, StringComparison.Ordinal);
        // An asynchronous export takes { signal }, as a worker call does.
        Assert.Contains("export interface NetWasmCallOptions {", types, StringComparison.Ordinal);
        Assert.Contains("  signal?: AbortSignal;", types, StringComparison.Ordinal);
        Assert.Contains("  \"FetchTitle\"(argument0: string | null, options?: NetWasmCallOptions): Promise<string | null>;", types, StringComparison.Ordinal);
        Assert.Contains("  \"Read\"(options?: NetWasmCallOptions): Promise<bigint>;", types, StringComparison.Ordinal);
        Assert.Contains("  \"Echo\"(argument0: Uint8Array | null, argument1: string): Uint8Array | null;", types,
            StringComparison.Ordinal);
        Assert.Contains("  \"Reset\"(): void;", types, StringComparison.Ordinal);
        Assert.Contains("  \"Scale\"(argument0: Int8Array | null, argument1: Int16Array | null, argument2: Uint16Array | null, argument3: Int32Array | null, argument4: Uint32Array | null): Float64Array | null;",
            types, StringComparison.Ordinal);
        Assert.Contains("  \"Widen\"(argument0: BigInt64Array | null, argument1: BigUint64Array | null, argument2: Float32Array | null, options?: NetWasmCallOptions): Promise<Float64Array | null>;",
            types, StringComparison.Ordinal);
        Assert.Contains("  \"Wrap\"(element: object | null): object | null;", types, StringComparison.Ordinal);
        Assert.Contains("  close(): Promise<void>;", types, StringComparison.Ordinal);
        Assert.Contains("  readonly failure: Promise<unknown>;", types, StringComparison.Ordinal);
        Assert.Contains("modules?: Record<string, object>;", types, StringComparison.Ordinal);
        Assert.Contains("environment?: Record<string, string>;", types, StringComparison.Ordinal);
        Assert.DoesNotContain("platform", types, StringComparison.Ordinal);
        Assert.Contains("stdout?: (line: string) => void;", types, StringComparison.Ordinal);
        Assert.Contains("export declare function open(options?: NetWasmPageOpenOptions): Promise<NetWasmPageModule>;", types,
            StringComparison.Ordinal);
    }

    // An edit replaces a hot-reload build's files under a page that stays, which reads what it opens each time it does.
    [Theory]
    [InlineData(false, "  return {0}openPage(Object.freeze({{ exports, options, files }})));")]
    [InlineData(true, "  return page.then(({{ openPage }}) => {0}openPage(Object.freeze({{ exports, options, checked, files }}))));")]
    public void AHotReloadBuildsModuleOpensTheLatestBuild(bool browser, string opening)
    {
        using var directory = TemporaryDirectory.Create();
        var output = Path.Combine(directory.Path, "Calculator.mjs");

        new PageEntryWriter().WriteModule(new(
            "netwasm.page.mjs", output, Path.Combine(directory.Path, "Calculator.d.mts"), Exports, Files)
        {
            OpensLatestBuild = true,
            StartsDownloads = browser,
        });

        var source = File.ReadAllText(output);
        Assert.Contains(string.Format(CultureInfo.InvariantCulture, opening,
            "fetch(new URL(\"./startup.json\", import.meta.url), { cache: \"no-store\" }).then(response => response.json()).then(files => "),
            source, StringComparison.Ordinal);
        Assert.DoesNotContain("App.wasm", source, StringComparison.Ordinal);
    }

    // The module gives the host its files, so nothing reads the deployment manifest. A browser page's module imports the bundle
    // when it loads, so the bundle and the files the host reads at the start download together.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void WritesAModuleThatListsItsHostsFiles(bool startsDownloads)
    {
        using var directory = TemporaryDirectory.Create();
        var output = Path.Combine(directory.Path, "App.mjs");

        new PageEntryWriter().WriteModule(new("netwasm.page.mjs", output, Path.Combine(directory.Path, "App.d.mts"), Exports,
            [new("App.wasm", "program", new string('3', 64), 1), new("tz/zones.bin", "time-zones", new string('4', 64), 2)])
        {
            StartsDownloads = startsDownloads,
        });

        var source = File.ReadAllText(output);
        Assert.Contains($$"""
            const files = Object.freeze([
              Object.freeze({ name: "App.wasm", kind: "program", sha256: "{{new string('3', 64)}}" }),
              Object.freeze({ name: "tz/zones.bin", kind: "time-zones", sha256: "{{new string('4', 64)}}" }),
            ]);

            """, source, StringComparison.Ordinal);
        Assert.Contains(startsDownloads
            ? "return page.then(({ openPage }) => openPage(Object.freeze({ exports, options, checked, files })));"
            : "return openPage(Object.freeze({ exports, options, files }));", source, StringComparison.Ordinal);
        string[] downloads = ["const page = import(\"./netwasm.page.mjs\");\npage.catch(() => {});\n", $"for (const [path, sha256] of [[\"App.wasm\", \"{new string('3', 64)}\"], [\"tz/zones.bin\", \"{new string('4', 64)}\"]]) {{",
            "  const response = fetch(url, { integrity: \"sha256-\" + btoa(digest) });", "  checked.set(url, response);"];
        Assert.All(downloads, line => Assert.Equal(startsDownloads, source.Contains(line, StringComparison.Ordinal)));
        // With a link that preloads the bundle, WebKit takes an old one from its cache after a reload.
        Assert.DoesNotContain("modulepreload", source, StringComparison.Ordinal);
        Assert.NotEqual(startsDownloads, source.StartsWith("import { openPage } from ", StringComparison.Ordinal));
        Assert.DoesNotContain("mount", source, StringComparison.Ordinal);
        Assert.DoesNotContain("deployment.json", source, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(PageHostPlatform.Browser, "host-page-browser.mjs")]
    [InlineData(PageHostPlatform.BrowserHotReload, "host-page-hot-reload.mjs")]
    [InlineData(PageHostPlatform.Node, "host-page-node.mjs")]
    public void WritesAGeneratedHostsEntryAroundItsProgram(PageHostPlatform platform, string root)
    {
        using var directory = TemporaryDirectory.Create();
        var output = Path.Combine(directory.Path, "page-entry.mjs");
        string Url(string name) => new Uri(Path.Combine(directory.Path, name)).AbsoluteUri;

        new PageEntryWriter().WriteHost(HostRequest(directory.Path, output) with { Platform = platform });

        Assert.Equal($$"""
            import { createHostPage } from "{{Url("hosting/" + root)}}";
            import { program } from "{{Url("App.host-program.mjs")}}";
            import * as consumer0 from "{{Url("analytics.mjs")}}";
            import * as consumer1 from "{{Url("host.mjs")}}";

            export const openPage = createHostPage({
              arguments: Object.freeze(["argument"]),
              environment: Object.freeze([
                Object.freeze({ name: "MODE", value: "test" }),
              ]),
              baseUrl: import.meta.url,
              modules: Object.freeze({
                "app.analytics": consumer0,
                "app.host": consumer1,
              }),
              program,
            });

            """, File.ReadAllText(output));
    }

    [Fact]
    public void WritesACustomHostsEntryWithoutTheBuildsOwnValues()
    {
        using var directory = TemporaryDirectory.Create();
        var output = Path.Combine(directory.Path, "host-entry.mjs");
        string Url(string name) => new Uri(Path.Combine(directory.Path, name)).AbsoluteUri;

        new PageEntryWriter().WriteHost(
            HostRequest(directory.Path, output) with { Platform = PageHostPlatform.Custom });

        Assert.Equal($$"""
            import { createCustomHost } from "{{Url("hosting/host-custom.mjs")}}";
            import { program } from "{{Url("App.host-program.mjs")}}";
            import * as consumer0 from "{{Url("analytics.mjs")}}";
            import * as consumer1 from "{{Url("host.mjs")}}";

            const build = netWasmHostBuild();
            export const files = build.files;
            export const createHost = createCustomHost({
              arguments: Object.freeze(["argument"]),
              environment: Object.freeze([
                Object.freeze({ name: "MODE", value: "test" }),
              ]),
              exports: build.exports,
              files,
              modules: Object.freeze({
                "app.analytics": consumer0,
                "app.host": consumer1,
              }),
              program,
            });

            """, File.ReadAllText(output));
    }

    // A page that loads its bundle when the module loads reaches its file mounts through the loaded bundle; before it
    // has loaded, nothing can be mounted.
    [Fact]
    public void ForwardsFileMountsToThePageBundleOnceItLoads()
    {
        using var directory = TemporaryDirectory.Create();
        var output = Path.Combine(directory.Path, "Files.mjs");

        new PageEntryWriter().WriteModule(new(
            "netwasm.page.mjs", output,
            Path.Combine(directory.Path, "Files.d.mts"), [new("Run", [], "i32", null)], Files)
        {
            FileMounts = true,
            StartsDownloads = true,
        });

        var source = File.ReadAllText(output);
        Assert.DoesNotContain("export { mount, sync, unmount }", source, StringComparison.Ordinal);
        Assert.Contains("export async function mount(guestPath, source) {\n  return (await page).mount(guestPath, source);\n}",
            source, StringComparison.Ordinal);
        Assert.Contains("export async function sync(guestPath) {\n  return (await page).sync(guestPath);\n}", source,
            StringComparison.Ordinal);
        Assert.Contains("  if (loaded === null) throw new TypeError(`'${guestPath}' is not mounted`);\n"
            + "  return loaded.unmount(guestPath);", source, StringComparison.Ordinal);
    }

    [Fact]
    public void PageAndWorkerDeclarationsPublishTheSameExports()
    {
        using var directory = TemporaryDirectory.Create();
        var page = Path.Combine(directory.Path, "App.d.mts");
        var worker = Path.Combine(directory.Path, "App.worker-client.d.mts");
        new PageEntryWriter().WriteModule(new(
            "netwasm.page.mjs", Path.Combine(directory.Path, "App.mjs"), page, Exports, Files));
        new WorkerEntryWriter().WriteClient(new(
            directory.Path, "App.worker.mjs", Path.Combine(directory.Path, "App.worker-client.mjs"), worker, Exports, Files));

        static string[] Members(string path) =>
            [.. ExportMember().Matches(File.ReadAllText(path)).Select(match => match.Groups[1].Value)];
        Assert.Equal(["Add", "Echo", "FetchTitle", "Read", "Reset", "Scale", "Widen"], Members(page));
        Assert.Equal(Members(page), Members(worker));
    }

    [Theory]
    [InlineData("close")]
    [InlineData("failure")]
    [InlineData("then")]
    public void RejectsExportNamesThePageSurfaceReserves(string name)
    {
        using var directory = TemporaryDirectory.Create();
        var request = new PageModuleRequest(
            "netwasm.page.mjs", Path.Combine(directory.Path, "App.mjs"), Path.Combine(directory.Path, "App.d.mts"),
            [new(name, [], "void", null)], Files);

        Assert.Throws<InvalidTaskInputException>(() => new PageEntryWriter().WriteModule(request));
        Assert.False(File.Exists(request.OutputPath));
    }

    [Fact]
    public void RejectsInvalidModulePublicationContracts()
    {
        using var directory = TemporaryDirectory.Create();
        var valid = new PageModuleRequest(
            "netwasm.page.mjs", Path.Combine(directory.Path, "App.mjs"), Path.Combine(directory.Path, "App.d.mts"), Exports, Files);
        var writer = new PageEntryWriter();
        foreach (var request in new[]
                 {
                     valid with { PageFileName = "" },
                     valid with { PageFileName = "nested/netwasm.page.mjs" },
                     valid with { Exports = [] },
                     valid with { OutputPath = "App.mjs" },
                     valid with { HostFiles = [] },
                     valid with { HostFiles = default },
                     valid with { HostFiles = [new("a", "program", "", 1), new("b", "program", "", 1)] },
                 })
        {
            Assert.Throws<ArgumentException>(() => writer.WriteModule(request));
        }
        // The application's exports are its own declarations, so a page that cannot host them is a deliberate error.
        foreach (var request in new[]
                 {
                     valid with { Exports = [new("Add", [], "void", null), new("Add", [], "void", null)] },
                     valid with { Exports = [new("Add", ["subscription"], "void", null)] },
                     valid with { Exports = [new("Add", [], "i32", "promise")] },
                     valid with { Exports = [new("Add", default, "i32", null)] },
                 })
        {
            Assert.Throws<InvalidTaskInputException>(() => writer.WriteModule(request));
        }
        Assert.Throws<ArgumentNullException>(() => writer.WriteModule(null!));
    }

    [Fact]
    public void RejectsInvalidHostConfiguration()
    {
        using var directory = TemporaryDirectory.Create();
        var valid = HostRequest(directory.Path, Path.Combine(directory.Path, "page-entry.mjs"));
        var writer = new PageEntryWriter();
        var module = Path.Combine(directory.Path, "host.mjs");
        foreach (var request in new[]
                 {
                     valid with { Modules = default },
                     valid with { Arguments = ["bad\0argument"] },
                     valid with { Environment = [new(" ", "value")] },
                     valid with { Environment = [new("MODE", "a"), new("MODE", "b")] },
                     valid with { Modules = [new("wasi:cli/environment@0.2.11", module)] },
                     valid with { Modules = [new("netwasm.host.v1", module)] },
                     valid with { Modules = [new("netwasm:platform/clock", module)] },
                     valid with { Modules = [new("app.host", module), new("app.host", module)] },
                     valid with { Modules = [new("app.host", "host.mjs")] },
                     valid with { HostingJavaScriptRoot = "hosting" },
                     valid with { ProgramPath = "App.host-program.mjs" },
                 })
        {
            Assert.Throws<ArgumentException>(() => writer.WriteHost(request));
        }
        Assert.Throws<ArgumentNullException>(() => writer.WriteHost(null!));
        Assert.Throws<ArgumentNullException>(() => writer.WriteHost(valid with { Modules = [null!] }));
    }

    private static PageHostEntryRequest HostRequest(string root, string output) => new(
        Path.Combine(root, "hosting"),
        output,
        [new("app.host", Path.Combine(root, "host.mjs")), new("app.analytics", Path.Combine(root, "analytics.mjs"))],
        ["argument"],
        [new("MODE", "test")],
        Path.Combine(root, "App.host-program.mjs"));

    [GeneratedRegex("^  \"([^\"]+)\"\\(", RegexOptions.Multiline)]
    private static partial Regex ExportMember();
}
