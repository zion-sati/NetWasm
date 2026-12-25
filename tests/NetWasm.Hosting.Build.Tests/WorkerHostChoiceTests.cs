// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Hosting.Build.JavaScript;

namespace NetWasm.Hosting.Build.Tests;

// A worker's host and its client are generated or general together.
public sealed class WorkerHostChoiceTests
{
    private static readonly WorkerHostEntryRequest Host =
        new("/hosting", "/worker-entry.mjs", [], ["one"], [new("A", "1")], [], "denyAll", false, [], false);

    private static readonly WorkerClientEntryRequest Client = new("/hosting", "App.worker.mjs", new string('1', 64), new string('2', 64),
        "/client.mjs", "/client.d.mts", [new("run", [], "void", null), new("add", ["i32", "i32"], "i32", null)]);

    private static readonly ImmutableArray<PageHostFile> Files = [new("App.wasm", "program", "aa", 1)];

    [Fact]
    public void AProgramModuleChoosesTheGeneratedHost()
    {
        var writer = new WorkerHostSourceWriter(new Named("general"), new Named("generated"));
        Assert.Equal("general", writer.Write(Host));
        Assert.Equal("generated", writer.Write(Host with { ProgramPath = "/program.mjs" }));
    }

    [Fact]
    public void AListOfFilesChoosesTheGeneratedClient()
    {
        var writer = new WorkerClientSourceWriter(new Named("general"), new Named("generated"));
        Assert.Equal("general", writer.Write(Client));
        Assert.Equal("generated", writer.Write(Client with { HostFiles = Files }));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheGeneratedHostStartsTheProgram(bool fileMounts)
    {
        var source = new GeneratedWorkerHostWriter().Write(Host with
        {
            ProgramPath = "/program.mjs",
            FileMounts = fileMounts,
            Imports = [new("b.module", "/b.mjs", ["run"]), new("a.module", "/a.mjs", [])],
        });
        Assert.StartsWith("import { startHostWorker } from \"file:///hosting/host-worker-browser.mjs\";", source, StringComparison.Ordinal);
        string[] always = ["import { program } from \"file:///program.mjs\";", "import * as consumer0 from \"file:///a.mjs\";",
            "    \"a.module\": consumer0,", "    \"b.module\": consumer1,", "  arguments: Object.freeze([\"one\"]),",
            "Object.freeze({ name: \"A\", value: \"1\" })", "  baseUrl: import.meta.url,", "  program,"];
        Assert.All(always, line => Assert.Contains(line, source, StringComparison.Ordinal));
        // The worker reads what the page mounted at once, and exports nothing itself.
        string[] forFiles = ["/browser-file-mounts.mjs\";", "FileReaderSync", "  fileMounts,"];
        Assert.All(forFiles, line => Assert.Equal(fileMounts, source.Contains(line, StringComparison.Ordinal)));
        Assert.DoesNotContain("export ", source, StringComparison.Ordinal);
        BrowserApiBindings.AssertNoneAtImport(source);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void TheGeneratedClientGivesTheFilesAndExports(bool fileMounts)
    {
        var source = new GeneratedWorkerClientWriter(new ListedWorkerFactoryWriter(new HostFileListWriter())).Write(Client with { HostFiles = Files, FileMounts = fileMounts });
        string[] always = ["import { createWorkerFactory } from \"file:///hosting/host-worker-client.mjs\";",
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

    // The files are read before the worker is made, whose first failure the page would miss while it waits.
    [Fact]
    public void AHotReloadBuildsClientReadsTheLatestFiles()
    {
        var source = new LatestWorkerFactoryWriter().Write(Client with { HostFiles = Files }, "make({ files })");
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
        new WorkerEntryWriter().WriteClient(request with { HostFiles = Files });
        Assert.Contains("createWorkerFactory({", File.ReadAllText(request.OutputPath), StringComparison.Ordinal);
        Assert.Throws<ArgumentException>("request", () => new WorkerEntryWriter().WriteClient(request with { HostFiles = [] }));
    }

    [Fact]
    public void MissingValuesAreRejected()
    {
        var named = new Named("a writer");
        var files = new HostFileListWriter();
        Assert.Throws<ArgumentNullException>("general", () => new WorkerHostSourceWriter(null!, named));
        Assert.Throws<ArgumentNullException>("generated", () => new WorkerHostSourceWriter(named, null!));
        Assert.Throws<ArgumentNullException>("general", () => new WorkerClientSourceWriter(null!, named));
        Assert.Throws<ArgumentNullException>("generated", () => new WorkerClientSourceWriter(named, null!));
        Assert.Throws<ArgumentNullException>("names", () => new GeneralWorkerClientWriter(null!, new PinnedWorkerStartupWriter()));
        Assert.Throws<ArgumentNullException>("startups", () => new GeneralWorkerClientWriter(new WorkerJavaScriptExportParameterNamer(), null!));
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
        IWorkerHostSourceWriter[] hosts = [new WorkerHostSourceWriter(named, named), new GeneralWorkerHostWriter(), new GeneratedWorkerHostWriter()];
        Assert.All(hosts, writer => Assert.Throws<ArgumentNullException>("request", () => writer.Write(null!)));
        IWorkerClientSourceWriter[] clients = [new WorkerClientSourceWriter(named, named),
            new GeneralWorkerClientWriter(new WorkerJavaScriptExportParameterNamer(), new PinnedWorkerStartupWriter()), new GeneratedWorkerClientWriter(named)];
        Assert.All(clients, writer => Assert.Throws<ArgumentNullException>("request", () => writer.Write(null!)));
        Assert.Throws<ArgumentNullException>(() => new GeneratedWorkerHostWriter().Write(Host));
        Assert.Throws<ArgumentException>("request", () => new ListedWorkerFactoryWriter(files).Write(Client, "make"));
    }

    private sealed class Named(string name) : IWorkerHostSourceWriter, IWorkerClientSourceWriter, IWorkerFactoryWriter
    {
        string IWorkerFactoryWriter.Write(WorkerClientEntryRequest request, string factory) => name;

        string IWorkerHostSourceWriter.Write(WorkerHostEntryRequest request) => name;

        string IWorkerClientSourceWriter.Write(WorkerClientEntryRequest request) => name;
    }
}
