// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.Tests;

public sealed class WorkerHostChoiceTests
{
    private static readonly ImmutableArray<PageHostFile> Files = [new("App.wasm", "program", "aa", 1)];

    // What a generated file imports is named by its full path, to which Windows adds the drive.
    private static string FileUrl(string path) => new Uri(Path.GetFullPath(path)).AbsoluteUri;

    private static readonly WorkerHostEntryRequest Host =
        new("/hosting", "/worker-entry.mjs", [], ["one"], [new("A", "1")], "/program.mjs");

    private static readonly WorkerClientEntryRequest Client = new("/hosting", "App.worker.mjs", "/client.mjs", "/client.d.mts",
        [new("run", [], "void", null), new("add", ["i32", "i32"], "i32", null)], Files);

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheGeneratedHostStartsTheProgram(bool fileMounts)
    {
        var source = new GeneratedWorkerHostWriter("host-worker-browser.mjs").Write(Host with
        {
            FileMounts = fileMounts,
            Modules = [new("b.module", "/b.mjs"), new("a.module", "/a.mjs")],
        });
        Assert.StartsWith($"import {{ startHostWorker }} from \"{FileUrl("/hosting/host-worker-browser.mjs")}\";", source, StringComparison.Ordinal);
        string[] always = [$"import {{ program }} from \"{FileUrl("/program.mjs")}\";", $"import * as consumer0 from \"{FileUrl("/a.mjs")}\";",
            "    \"a.module\": consumer0,", "    \"b.module\": consumer1,", "  arguments: Object.freeze([\"one\"]),",
            "Object.freeze({ name: \"A\", value: \"1\" })", "  baseUrl: import.meta.url,", "  program,"];
        Assert.All(always, line => Assert.Contains(line, source, StringComparison.Ordinal));
        // The worker reads what the page mounted at once, and exports nothing itself.
        string[] forFiles = ["/loaded-file-mounts.mjs\";", "./netwasm.file-mounting.mjs", "/browser-in-place-file.mjs\";", "FileReaderSync", ", openInPlace }", "  fileMounts,"];
        Assert.All(forFiles, line => Assert.Equal(fileMounts, source.Contains(line, StringComparison.Ordinal)));
        Assert.DoesNotContain("export ", source, StringComparison.Ordinal);
        BrowserApiBindings.AssertNoneAtImport(source);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyABuildWithStackTraceNamesGetsTheirReader(bool names)
    {
        var source = new GeneratedWorkerHostWriter("host-worker-browser.mjs").Write(Host with { StackTraceNames = names });
        string[] lines = ["import { readOptionalStackTraceSymbols as readStackTraceNames } from ", "/optional-symbol-sidecars.mjs\";", "  readStackTraceNames,"];
        Assert.All(lines, line => Assert.Equal(names, source.Contains(line, StringComparison.Ordinal)));
    }

    [Theory]
    [InlineData("", "")]
    [InlineData("json", "import { readTypeNames as readTypeNames } from ")]
    [InlineData("symbols", "import { readTypeSymbols as readTypeNames } from ")]
    public void AWorkerGetsTheReaderOfTheTypeNamesItsBuildPublishes(string published, string import)
    {
        var source = new GeneratedWorkerHostWriter("host-worker-browser.mjs").Write(Host with { TypeNames = TypeNameReader.For(published) });
        Assert.Contains(import, source, StringComparison.Ordinal);
        Assert.Equal(published.Length != 0, source.Contains("  readTypeNames,", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheGeneratedClientGivesTheFilesAndExports(bool fileMounts)
    {
        var source = new GeneratedWorkerClientWriter(new ListedWorkerFactoryWriter(new HostFileListWriter())).Write(Client with { FileMounts = fileMounts });
        string[] always = [$"import {{ createWorkerFactory }} from \"{FileUrl("/hosting/host-worker-client.mjs")}\";",
            "{ name: \"App.wasm\", kind: \"program\", sha256: \"aa\" }", "export const createWorker = createWorkerFactory({", "    \"add\": 2,\n    \"run\": 0,", "  files,",
            "new Worker(new URL(\"./App.worker.mjs\", import.meta.url), { type: \"module\" })"];
        Assert.All(always, line => Assert.Contains(line, source.ReplaceLineEndings("\n"), StringComparison.Ordinal));
        string[] forFiles = ["/worker-file-mounts.mjs\";", "export const { mount, unmount, sync } = fileMounts;", "  fileMounts,"];
        Assert.All(forFiles, line => Assert.Equal(fileMounts, source.Contains(line, StringComparison.Ordinal)));
        BrowserApiBindings.AssertNoneAtImport(source);
    }

    [Fact]
    public void AHotReloadBuildChoosesTheLatestFiles()
    {
        var writer = new WorkerFactoryWriter(new Named("listed"), new Named("latest"));
        Assert.Equal("listed", writer.Write(Client, "make"));
        Assert.Equal("latest", writer.Write(Client with { OpensLatestBuild = true }, "make"));
    }

    [Theory]
    [InlineData(false, "host-worker-browser.mjs")]
    [InlineData(true, "host-worker-hot-reload.mjs")]
    public void AHotReloadBuildsWorkerRunsOnItsOwnHost(bool hotReload, string root)
    {
        using var directory = TemporaryDirectory.Create();
        var request = Host with
        {
            HostingJavaScriptRoot = directory.Path,
            OutputPath = Path.Combine(directory.Path, "worker.mjs"),
            ProgramPath = Path.Combine(directory.Path, "program.mjs"),
            HotReload = hotReload,
        };
        new WorkerEntryWriter().WriteHost(request);
        Assert.Contains($"/{root}\";", File.ReadAllText(request.OutputPath), StringComparison.Ordinal);
    }

    // The files are read before the worker is made, whose first failure the page would miss while it waits.
    [Fact]
    public void AHotReloadBuildsClientReadsTheLatestFiles()
    {
        var source = new LatestWorkerFactoryWriter().Write(Client, "make({ files })");
        Assert.Equal("""
            export async function createWorker(options) {
              const files = await fetch(new URL("./startup.json", import.meta.url), { cache: "no-store" }).then(response => response.json());
              return make({ files })(options);
            }

            """, source);
    }

    [Fact]
    public void AClientNeedsExactlyOneProgram()
    {
        using var directory = TemporaryDirectory.Create();
        var request = Client with
        {
            HostingJavaScriptRoot = directory.Path,
            OutputPath = Path.Combine(directory.Path, "client.mjs"),
            DeclarationPath = Path.Combine(directory.Path, "client.d.mts"),
        };
        new WorkerEntryWriter().WriteClient(request);
        Assert.Contains("createWorkerFactory({", File.ReadAllText(request.OutputPath), StringComparison.Ordinal);
        Assert.Throws<ArgumentException>("request", () => new WorkerEntryWriter().WriteClient(request with { HostFiles = [] }));
    }

    [Fact]
    public void MissingValuesAreRejected()
    {
        var named = new Named("a writer");
        var files = new HostFileListWriter();
        Assert.Throws<ArgumentNullException>("factories", () => new GeneratedWorkerClientWriter(null!));
        Assert.Throws<ArgumentNullException>("files", () => new ListedWorkerFactoryWriter(null!));
        Assert.Throws<ArgumentNullException>("listed", () => new WorkerFactoryWriter(null!, named));
        Assert.Throws<ArgumentNullException>("latest", () => new WorkerFactoryWriter(named, null!));
        IWorkerFactoryWriter[] factories = [new WorkerFactoryWriter(named, named), new ListedWorkerFactoryWriter(files), new LatestWorkerFactoryWriter()];
        Assert.All(factories, writer => Assert.Throws<ArgumentNullException>("request", () => writer.Write(null!, "make")));
        Assert.All(factories[1..], writer => Assert.Throws<ArgumentException>("factory", () => writer.Write(Client, " ")));
        Assert.Throws<ArgumentNullException>("files", () => new ListedPageBuildWriter(null!));
        Assert.Throws<ArgumentNullException>("files", () => files.Write("files", null!));
        Assert.Throws<ArgumentException>("name", () => files.Write(" ", Files));
        Assert.Throws<ArgumentNullException>("request", () => new GeneratedWorkerHostWriter("host-worker-browser.mjs").Write(null!));
        var host = new GeneratedWorkerHostWriter("host.mjs");
        Assert.Throws<ArgumentNullException>("root", () => new GeneratedWorkerHostWriter(null!));
        Assert.Throws<ArgumentNullException>("ordinary", () => new WorkerHostSourceWriter(null!, host));
        Assert.Throws<ArgumentNullException>("hotReload", () => new WorkerHostSourceWriter(host, null!));
        Assert.Throws<ArgumentNullException>("request", () => new WorkerHostSourceWriter(host, host).Write(null!));
        Assert.Throws<ArgumentNullException>("request", () => new GeneratedWorkerClientWriter(named).Write(null!));
    }

    private sealed class Named(string name) : IWorkerFactoryWriter
    {
        public string Write(WorkerClientEntryRequest request, string factory) => name;
    }
}
