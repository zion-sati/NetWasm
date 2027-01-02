// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Hosting.Build.HotReload;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Hosting.Build.Tests.HotReload;

// A Debug build that has hot reload puts the page's side of it into its site: every page and every generated module that
// starts a program loads one module, which reads the newest build's record and gives the page its patches.
public sealed class HotReloadSiteTests : IDisposable
{
    private const string Module = "browser/netwasm.hot-reload.mjs";
    private readonly TemporaryDirectory _directory = TemporaryDirectory.Create();

    public void Dispose() => _directory.Dispose();

    private string Write(string name, string content)
    {
        var path = Path.Combine(_directory.Path, name);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, content, Encoding.Latin1);
        return path;
    }

    private HotReloadSiteFile Site(string path, string content = "") => new(Write(path, content), path);

    private HotReloadProgram Program(string path, string build = "b", string? from = null, string? restart = null, string? patch = null,
        string? module = null, string? load = null) =>
        new(Site(path, build), new(Path.GetFileNameWithoutExtension(path), build, module ?? build, from, restart), patch, load);

    [Theory]
    [InlineData("index.html", "./browser/netwasm.hot-reload.mjs")]
    [InlineData("docs/a.html", "../browser/netwasm.hot-reload.mjs")]
    [InlineData("browser/app.mjs", "./netwasm.hot-reload.mjs")]
    [InlineData("browser/workers/Sum/Sum.worker.mjs", "../../netwasm.hot-reload.mjs")]
    public void AnAddressIsRelativeToTheFileThatNamesIt(string page, string address) =>
        Assert.Equal(address, RelativeAddress.From(page, Module));

    [Fact]
    public void AnAddressEscapesItsFolders() => Assert.Equal("./my%20app/a.mjs", RelativeAddress.From("index.html", "my app/a.mjs"));

    [Theory]
    [InlineData("<!DOCTYPE html><html lang=\"a>b\"><head><title>x</title>", "<!DOCTYPE html><html lang=\"a>b\"><head>|<title>x</title>")]
    [InlineData("<!doctype html>\n<p>x", "<!doctype html>|\n<p>x")]
    [InlineData("<HTML><p>x", "<HTML>|<p>x")]
    [InlineData("<html><header>x", "<html>|<header>x")]
    [InlineData("<html><!-- <head> --><p>x", "<html>|<!-- <head> --><p>x")]
    [InlineData("<head><script>'<base href=\"/\"><head>'</script>", "<head>|<script>'<base href=\"/\"><head>'</script>")]
    [InlineData("<head><base target=_blank><p>", "<head>|<base target=_blank><p>")]
    [InlineData("<head><script type=\"importmap\">{}</script><script src=a.js></script>",
        "<head><script type=\"importmap\">{}</script>|<script src=a.js></script>")]
    [InlineData("<head><meta charset=latin1>\u00e9", "<head>|<meta charset=latin1>\u00e9")]
    public void APageLoadsTheModuleAsEarlyAsItCan(string page, string expected)
    {
        var text = new HtmlPageRewriter().Rewrite(Site("index.html", page), Module);

        Assert.Equal(expected.Replace("|", "<script type=\"module\" src=\"./browser/netwasm.hot-reload.mjs\"></script>", StringComparison.Ordinal), text);
    }

    // A base with a whole path is the site's root, wherever a server puts it.
    [Theory]
    [InlineData("/", "./browser/netwasm.hot-reload.mjs")]
    [InlineData("/app/", "./browser/netwasm.hot-reload.mjs")]
    [InlineData("https://example.org/app/", "./browser/netwasm.hot-reload.mjs")]
    [InlineData("http://[", "./browser/netwasm.hot-reload.mjs")]
    [InlineData("./", "../browser/netwasm.hot-reload.mjs")]
    [InlineData("../", "./browser/netwasm.hot-reload.mjs")]
    [InlineData("a b/", "../../browser/netwasm.hot-reload.mjs")]
    public void APagesBaseIsWhereTheAddressStarts(string address, string expected)
    {
        foreach (var quoted in new[] { $"\"{address}\"", $"'{address}'" })
        {
            var text = new HtmlPageRewriter().Rewrite(Site("docs/index.htm", $"<head><base href={quoted}><p>"), Module);

            Assert.Equal($"<head><base href={quoted}><script type=\"module\" src=\"{expected}\"></script><p>", text);
        }
    }

    [Fact]
    public void APartOfAPageAndOtherFilesStayAsTheyAre()
    {
        var pages = new HtmlPageRewriter();

        Assert.Null(pages.Rewrite(Site("part.html", "<template><p>x</p></template>"), Module));
        Assert.Null(pages.Rewrite(Site("page.txt", "<html>"), Module));
        Assert.Null(new GeneratedModuleRewriter().Rewrite(Site("app.mjs", "x"), Module));
        Assert.Throws<ArgumentNullException>(() => pages.Rewrite(null!, Module));
        Assert.Throws<ArgumentNullException>(() => new GeneratedModuleRewriter().Rewrite(null!, Module));
    }

    [Fact]
    public void AModuleThatStartsAProgramImportsHotReload()
    {
        var file = Site("browser/workers/Sum/Sum.worker.mjs", "first();\nsecond();") with { StartsProgram = true };

        Assert.Equal("import \"../../netwasm.hot-reload.mjs\"; first();\nsecond();", new GeneratedModuleRewriter().Rewrite(file, Module));
    }

    [Fact]
    public void AProgramIsAModuleWithItsBuildBesideIt()
    {
        var app = Site("browser/App.wasm");
        var sum = Site("browser/workers/Sum/Sum.wasm");
        Write("browser/App.wasm.hot-reload.json", """{ "program": "App", "build": "b", "module": "0", "from": "a", "restart": null }""");
        var load = Write("browser/App.wasm.load.wasm", "load");
        var patch = Write("browser/App.wasm.patch.wasm", "patch");
        Write("browser/workers/Sum/Sum.wasm.hot-reload.json", """{ "program": "Sum", "build": "y", "module": "y", "from": null, "restart": "Sum.Gone was removed" }""");

        var programs = new HotReloadProgramReader().Read([app, Site("browser/other.wasm"), sum]);

        Assert.Equal([new(app, new("App", "b", "0", "a", null), patch, load), new(sum, new("Sum", "y", "y", null, "Sum.Gone was removed"), null, null)], programs);
        Assert.Throws<ArgumentNullException>(() => new HotReloadProgramReader().Read(null!));
    }

    [Fact]
    public void ADigestLeavesOutWhatAnEditOfAProgramChanges()
    {
        string Digest(string edit, string other = "", string native = "", string path = "a.css")
        {
            var library = Write("lib/native.a", native);
            var program = Program("browser/App.wasm", edit);
            program = program with { Module = program.Module with { NativeLibraries = [library] } };
            return new SiteDigestCalculator().Calculate(
            [
                program.Module, Site("browser/App.wasm.type-symbols", edit), Site("browser/App.wasm.method-symbols", edit),
                Site("browser/deployment.json", edit), Site("browser/startup.json", edit), Site(path, other),
            ], [program]);
        }

        var digest = Digest("1");
        Assert.Matches("^[0-9a-f]{64}$", digest);
        Assert.Equal(digest, Digest("2"));
        Assert.Equal(4, new HashSet<string> { digest, Digest("1", other: "x"), Digest("1", native: "x"), Digest("1", path: "b.css") }.Count);
        Assert.Throws<ArgumentNullException>(() => new SiteDigestCalculator().Calculate(null!, []));
        Assert.Throws<ArgumentNullException>(() => new SiteDigestCalculator().Calculate([], null!));
    }

    [Fact]
    public void ADigestIsOfTheFilesAndNotTheirOrder()
    {
        var (a, b) = (Site("deployment.json", "1"), Site("b.js", "2"));
        var (sum, app) = (Program("w/Sum.wasm"), Program("App.wasm"));
        var digests = new SiteDigestCalculator();

        Assert.Equal(digests.Calculate([a, b], [sum, app]), digests.Calculate([b, a], [app, sum]));
        // Without a program beside it, the file is the site's own.
        Assert.NotEqual(digests.Calculate([a, b], []), digests.Calculate([b], []));
    }

    [Fact]
    public void TheRecordNamesEachProgramsBuildAndPatch()
    {
        var patch = Write("App.patch", "patch");
        var text = new HotReloadRecordFormatter().Format("site", Module,
            [Program("browser/App.wasm", "b", "a", patch: patch, module: "0", load: Write("App.load", "load")), Program("browser/workers/Sum/Sum.wasm", "y", restart: "Sum.Gone was removed")]);

        static string Sha256(ReadOnlySpan<byte> content) => Convert.ToHexStringLower(SHA256.HashData(content));
        Assert.Equal($$"""
            {
              "site": "site",
              "programs": {
                "App": {
                  "build": "b",
                  "module": "0",
                  "from": "a",
                  "patch": {
                    "path": "./App.wasm.patch.wasm",
                    "sha256": "{{Sha256("patch"u8)}}"
                  },
                  "load": {
                    "path": "./App.wasm.load.wasm",
                    "sha256": "{{Sha256("load"u8)}}"
                  },
                  "restart": null
                },
                "Sum": {
                  "build": "y",
                  "module": "y",
                  "from": null,
                  "patch": null,
                  "load": null,
                  "restart": "Sum.Gone was removed"
                }
              }
            }
            """.ReplaceLineEndings("\n"), text);
        Assert.Throws<ArgumentNullException>(() => new HotReloadRecordFormatter().Format("site", Module, null!));
    }

    // The entry of a program changes by an edit, and the rest is what the last build wrote.
    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public void AnUpdatedRecordIsTheOneABuildWrites(int edited)
    {
        HotReloadProgram[] last = [Program("browser/App.wasm", "b", "a", patch: Write("App.patch", "patch"), load: Write("App.load", "load")), Program("workers/S\u00fcm + 1.wasm"), Program("browser/Third.wasm", "z")];
        HotReloadProgram[] next = [.. last];
        next[edited] = Program(last[edited].Module.SitePath, "c", "b", patch: Write("next.patch", "next patch"), module: "0", load: Write("next.load", "next load"));
        var formatter = new HotReloadRecordFormatter();

        var updated = new HotReloadRecordUpdater().Update(formatter.Format("site", Module, last), Module, next[edited]);

        Assert.Equal(formatter.Format("site", Module, next), updated);
    }

    [Fact]
    public void ARecordWithoutTheProgramIsNotUpdated()
    {
        var (records, program) = (new HotReloadRecordUpdater(), Program("browser/App.wasm"));
        var record = new HotReloadRecordFormatter().Format("site", Module, [Program("browser/Other.wasm")]);

        Assert.Null(records.Update(record, Module, program));
        Assert.Throws<ArgumentNullException>("record", () => records.Update(null!, Module, program));
        Assert.Throws<ArgumentNullException>("program", () => records.Update(record, Module, null!));
    }

    [Fact]
    public void AFileWithItsContentIsNotWrittenAgain()
    {
        var files = new ChangedFileWriter();
        var path = Path.Combine(_directory.Path, "new", "a.txt");

        files.Write(path, [1]);
        File.SetLastWriteTimeUtc(path, DateTime.UnixEpoch);
        files.Write(path, [1]);
        Assert.Equal(DateTime.UnixEpoch, File.GetLastWriteTimeUtc(path));
        files.Write(path, [2]);
        Assert.Equal([2], File.ReadAllBytes(path));
        Assert.Equal([path], Directory.GetFiles(Path.GetDirectoryName(path)!));
        Assert.Throws<ArgumentException>(() => files.Write("", []));
        Assert.Throws<ArgumentNullException>(() => files.Write(path, null!));
    }

    [Fact]
    public void TheSiteGetsTheModuleThePatchesAndTheRecord()
    {
        var page = Site("index.html", "<head>");
        var outside = Site("a.html", "<head>") with { SitePath = "../outside/a.html" };
        var program = Program("browser/App.wasm", patch: Write("App.patch", "patch"), load: Write("App.load", "load"));
        var unpatched = Program("browser/Sum.wasm");
        var output = Path.Combine(_directory.Path, "obj");
        var writer = new HotReloadSiteWriter(new Programs(program, unpatched), new Digests(),
            [new HtmlPageRewriter(), new GeneratedModuleRewriter()], new HotReloadRecordFormatter(), new ChangedFileWriter());

        var site = writer.Write(new([program.Module, page, outside], Module, Write("module.mjs", "const site = \"NETWASM_SITE_DIGEST\";"), output));

        Assert.Equal(
            [(1, Path.Combine(output, "files", "index.html")), (2, Path.Combine(output, "files", "__", "outside", "a.html"))],
            site.Replaced.Select(static file => (file.Key, file.Value)));
        Assert.Equal("<head><script type=\"module\" src=\"./browser/netwasm.hot-reload.mjs\"></script>", File.ReadAllText(site.Replaced[1]));
        Assert.Equal([(Path.Combine(output, "netwasm.hot-reload.mjs"), Module), (program.PatchPath!, "browser/App.wasm.patch.wasm"),
            (program.LoadPatchPath!, "browser/App.wasm.load.wasm")],
            site.Added.Select(static file => (file.SourcePath, file.SitePath)));
        Assert.Equal("const site = \"digest of 3\";", File.ReadAllText(site.Added[0].SourcePath));
        Assert.Equal("browser/netwasm.hot-reload.json", site.Record.SitePath);
        using var record = JsonDocument.Parse(File.ReadAllText(site.Record.SourcePath));
        Assert.Equal("digest of 3", record.RootElement.GetProperty("site").GetString());
    }

    [Fact]
    public void ASiteWriterNeedsAllItsParts()
    {
        var (programs, digests, records, files) = (new HotReloadProgramReader(), new SiteDigestCalculator(), new HotReloadRecordFormatter(), new ChangedFileWriter());

        Assert.Throws<ArgumentNullException>("programs", () => new HotReloadSiteWriter(null!, digests, [], records, files));
        Assert.Throws<ArgumentNullException>("digests", () => new HotReloadSiteWriter(programs, null!, [], records, files));
        Assert.Throws<ArgumentNullException>("rewriters", () => new HotReloadSiteWriter(programs, digests, null!, records, files));
        Assert.Throws<ArgumentNullException>("records", () => new HotReloadSiteWriter(programs, digests, [], null!, files));
        Assert.Throws<ArgumentNullException>("files", () => new HotReloadSiteWriter(programs, digests, [], records, null!));
        Assert.Throws<ArgumentNullException>("request", () => new HotReloadSiteWriter(programs, digests, [], records, files).Write(null!));
        Assert.IsType<HotReloadSiteWriter>(HotReloadSiteWriterFactory.Create());
    }

    [Fact]
    public void TheTaskGivesBackTheSitesFiles()
    {
        var writer = new Writer();
        var page = new TaskItem(Write("index.html", ""), new Dictionary<string, string> { ["RelativePath"] = "docs\\index.html", ["Role"] = "page" });
        var module = new TaskItem(Write("App.wasm", ""), new Dictionary<string, string>
        {
            ["RelativePath"] = "App.wasm",
            ["StartsProgram"] = "True",
            ["NativeLibraries"] = "/a.a;/b.a",
        });
        var task = new NetWasmWriteHotReloadSiteTask(writer) { Files = [page, module], ModuleSitePath = Module, ModuleSourcePath = "m", OutputDirectory = "o" };

        Assert.True(task.Execute());

        Assert.Equal((Module, "m", "o"), (writer.Request!.ModuleSitePath, writer.Request.ModuleSourcePath, writer.Request.OutputDirectory));
        Assert.Equal([("docs/index.html", false), ("App.wasm", true)], writer.Request.Files.Select(static file => (file.SitePath, file.StartsProgram)));
        Assert.Equal(["/a.a", "/b.a"], writer.Request.Files[1].NativeLibraries);
        Assert.Equal(["new.html", module.ItemSpec, "added"], task.SiteFiles.Select(static file => file.ItemSpec));
        Assert.Equal(["docs\\index.html", "App.wasm", "added.mjs"], task.SiteFiles.Select(static file => file.GetMetadata("RelativePath")));
        Assert.Equal("page", task.SiteFiles[0].GetMetadata("Role"));
        Assert.Equal("PreserveNewest", task.SiteFiles[2].GetMetadata("CopyToPublishDirectory"));
        Assert.Equal("record", task.RecordPath);
    }

    [Fact]
    public void ARecordIsPlacedInOneStep()
    {
        var (record, destination) = (Write("next/a.json", "{}"), Path.Combine(_directory.Path, "site", "a.json"));

        Assert.True(new NetWasmPlaceHotReloadRecordTask { RecordPath = record, Destination = destination }.Execute());

        Assert.Equal("{}", File.ReadAllText(destination));
    }

    [Fact]
    public void AFileThatCannotBeReadFailsTheBuild()
    {
        var engine = new Engine();
        var missing = Path.Combine(_directory.Path, "missing");

        Assert.False(new NetWasmWriteHotReloadSiteTask { BuildEngine = engine, ModuleSitePath = Module, ModuleSourcePath = missing, OutputDirectory = _directory.Path }.Execute());
        Assert.False(new NetWasmPlaceHotReloadRecordTask { BuildEngine = engine, RecordPath = missing, Destination = missing }.Execute());

        Assert.Equal(2, engine.Errors.Count);
        Assert.All(engine.Errors, static error => Assert.StartsWith("NWSDK136: ", error, StringComparison.Ordinal));
        Assert.Throws<ArgumentNullException>(() => new NetWasmWriteHotReloadSiteTask(null!));
        Assert.Throws<ArgumentNullException>(() => new NetWasmPlaceHotReloadRecordTask(null!));
    }

    private sealed class Programs(params HotReloadProgram[] programs) : IHotReloadProgramReader
    {
        public IReadOnlyList<HotReloadProgram> Read(IReadOnlyList<HotReloadSiteFile> files) => programs;
    }

    private sealed class Digests : ISiteDigestCalculator
    {
        public string Calculate(IReadOnlyList<HotReloadSiteFile> files, IReadOnlyList<HotReloadProgram> programs) => $"digest of {files.Count}";
    }

    private sealed class Writer : IHotReloadSiteWriter
    {
        public HotReloadSiteRequest? Request { get; private set; }

        public HotReloadSite Write(HotReloadSiteRequest request)
        {
            Request = request;
            return new(new Dictionary<int, string> { [0] = "new.html" }, [new("added", "added.mjs")], new("record", "record.json"));
        }
    }

    private sealed class Engine : IBuildEngine
    {
        public List<string> Errors { get; } = [];
        public bool ContinueOnError => false;
        public int LineNumberOfTaskNode => 0;
        public int ColumnNumberOfTaskNode => 0;
        public string ProjectFileOfTaskNode => "";
        public bool BuildProjectFile(string projectFileName, string[] targetNames, System.Collections.IDictionary globalProperties, System.Collections.IDictionary targetOutputs) => false;
        public void LogCustomEvent(CustomBuildEventArgs e) { }
        public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e.Message!);
        public void LogMessageEvent(BuildMessageEventArgs e) { }
        public void LogWarningEvent(BuildWarningEventArgs e) { }
    }
}
