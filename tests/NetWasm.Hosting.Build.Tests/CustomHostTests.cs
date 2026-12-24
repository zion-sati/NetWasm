// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Hosting.Build.JavaScript;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Hosting.Build.Tests;

public sealed class CustomHostTests
{
    private static readonly WorkerJavaScriptExport Add = new("Add", ["i32"], "i32", null);
    private static readonly PageHostFile Names = new("App.wasm.type-symbols", "type-names", "aa", 12);
    private static readonly PageHostFile Piece = new("App.reports.lazy.wasm", "lazy-piece", "cc", 7);
    private static readonly PageHostFile Zones = new("zones.bin", "time-zones", "bb", 5_000_000_000);

    [Fact]
    public void TheBuildsValuesFollowTheBundle() =>
        Assert.Equal("""
            bundled();
            function netWasmHostBuild() {
              return {
                exports: Object.freeze(["Add", "a\u0022b"]),
                files: Object.freeze([
                  Object.freeze({ name: "App.wasm.type-symbols", kind: "type-names", size: 12, sha256: "aa" }),
                  Object.freeze({ name: "zones.bin", kind: "time-zones", size: 5000000000, sha256: "bb" }),
                ]),
              };
            }

            """, new CustomHostModuleWriter().Write("bundled();", [Add, Add with { Name = "a\"b" }], [Names, Zones]), ignoreLineEndingDifferences: true);

    [Fact]
    public void AnAppWithoutFilesDeclaresNoReadFile()
    {
        var types = Declare();
        Assert.StartsWith("the app\n/** A published file", types, StringComparison.Ordinal);
        Assert.DoesNotContain("readFile", types, StringComparison.Ordinal);
        Assert.Contains("export interface NetWasmHostOptions extends NetWasmPageOpenOptions {\n}\n", types, StringComparison.Ordinal);
        Assert.Contains("export declare const files: readonly NetWasmHostFile[];\n", types, StringComparison.Ordinal);
        Assert.EndsWith(
            "createHost(module: WebAssembly.Module, options?: NetWasmHostOptions): Promise<NetWasmPageModule>;\n", types, StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyTimeZoneDataMakesReadFileRequired()
    {
        var optional = Declare(Names);
        Assert.Contains("  readFile?: (file: NetWasmHostFile) =>", optional, StringComparison.Ordinal);
        Assert.Contains("options?: NetWasmHostOptions", optional, StringComparison.Ordinal);
        var required = Declare(Names, Zones);
        Assert.Contains("  readFile: (file: NetWasmHostFile) =>", required, StringComparison.Ordinal);
        Assert.Contains("options: NetWasmHostOptions", required, StringComparison.Ordinal);
    }

    [Fact]
    public void OnlyASplitAppDeclaresLoadPieceAndThenRequiresIt()
    {
        Assert.DoesNotContain("loadPiece", Declare(Names), StringComparison.Ordinal);
        var split = Declare(Piece);
        Assert.Contains("  loadPiece: (piece: NetWasmHostFile) => WebAssembly.Module | Promise<WebAssembly.Module>;\n}\n", split, StringComparison.Ordinal);
        Assert.Contains("options: NetWasmHostOptions", split, StringComparison.Ordinal);
        Assert.DoesNotContain("readFile", split, StringComparison.Ordinal);
        Assert.Contains("  readFile?: (file: NetWasmHostFile) =>", Declare(Names, Piece), StringComparison.Ordinal);
    }

    [Fact]
    public void ThePiecesOfASplitAppAreAmongItsFiles()
    {
        var parts = new Parts();
        var (task, _) = Task(new NetWasmWriteCustomHostTask(parts, new PageHostFileSelector()));
        task.PublishedFiles =
            [.. task.PublishedFiles, Item(("RelativePath", Piece.Name), ("Role", "lazy-piece"), ("Sha256", Piece.Sha256), ("Size", "7"))];
        Assert.True(task.Execute());
        Assert.Equal([Names, Piece], parts.Request!.Files);
    }

    [Fact]
    public void TheModuleAndItsTypesAreWrittenFromOneRequest()
    {
        using var directory = TemporaryDirectory.Create();
        var parts = new Parts();
        var (module, types) = WriteFiles(directory.Path, parts, [Add with { Name = "b" }, Add with { Name = "a" }]);
        Assert.Equal("bundle;a,b;App.wasm.type-symbols\n", module);
        Assert.Equal("a,b;App.wasm.type-symbols\n", types);
        Assert.Equal(["b", "a"], parts.Validated);
    }

    [Fact]
    public void ARejectedExportWritesNothing()
    {
        using var directory = TemporaryDirectory.Create();
        Assert.Throws<ArgumentException>(() => WriteFiles(directory.Path, new Parts { Rejects = true }, [Add]));
        Assert.False(Directory.Exists(Path.Combine(directory.Path, "site")));
    }

    [Fact]
    public void TheTaskPassesEverythingButTheProgram()
    {
        var parts = new Parts();
        var (task, engine) = Task(new NetWasmWriteCustomHostTask(parts, new PageHostFileSelector()));
        Assert.True(task.Execute());
        Assert.Empty(engine.Errors);
        var request = parts.Request!;
        Assert.Equal((Path.GetFullPath("netwasm.host.mjs"), Path.GetFullPath("App.host.mjs"), Path.GetFullPath("App.host.d.mts")),
            (request.BundlePath, request.OutputPath, request.DeclarationPath));
        Assert.Equal("Add", Assert.Single(request.Exports).Name);
        Assert.Equal(Names, Assert.Single(request.Files));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void OnlyAnAppThatUsesFilesDeclaresItsMounts(bool fileMounts)
    {
        var types = new CustomHostDeclarationWriter(new Parts()).Write([Add], [], fileMounts);
        Assert.Equal(fileMounts, types.Contains("export declare function mount(guestPath: string", StringComparison.Ordinal));
    }

    [Fact]
    public void TheTaskPassesOnWhetherTheAppUsesFiles()
    {
        var parts = new Parts();
        var (task, _) = Task(new NetWasmWriteCustomHostTask(parts, new PageHostFileSelector()));
        task.FileMounts = true;
        Assert.True(task.Execute());
        Assert.True(parts.Request!.FileMounts);
    }

    [Fact]
    public void TheTasksOwnWriterReportsAFailure()
    {
        var (task, engine) = Task(new NetWasmWriteCustomHostTask());
        task.BundlePath = "missing-bundle.mjs";
        Assert.False(task.Execute());
        var error = Assert.Single(engine.Errors);
        Assert.StartsWith("NWSDK129: ", error, StringComparison.Ordinal);
        Assert.Contains("missing-bundle.mjs", error, StringComparison.Ordinal);
    }

    [Fact]
    public void MissingValuesAreRejected()
    {
        var parts = new Parts();
        var module = new CustomHostModuleWriter();
        var types = new CustomHostDeclarationWriter(parts);
        Assert.Throws<ArgumentNullException>("bundle", () => module.Write(null!, [], []));
        Assert.Throws<ArgumentNullException>("exports", () => module.Write("", null!, []));
        Assert.Throws<ArgumentNullException>("files", () => module.Write("", [], null!));
        Assert.Throws<ArgumentNullException>("app", () => new CustomHostDeclarationWriter(null!));
        Assert.Throws<ArgumentNullException>("exports", () => types.Write(null!, [], false));
        Assert.Throws<ArgumentNullException>("files", () => types.Write([], null!, false));
        Assert.Throws<ArgumentNullException>("validator", () => new CustomHostFileWriter(null!, parts, parts));
        Assert.Throws<ArgumentNullException>("modules", () => new CustomHostFileWriter(parts, null!, parts));
        Assert.Throws<ArgumentNullException>("declarations", () => new CustomHostFileWriter(parts, parts, null!));
        Assert.Throws<ArgumentNullException>("request", () => new CustomHostFileWriter(parts, parts, parts).Write(null!));
        Assert.Throws<ArgumentNullException>("writer", () => new NetWasmWriteCustomHostTask(null!, new PageHostFileSelector()));
        Assert.Throws<ArgumentNullException>("files", () => new NetWasmWriteCustomHostTask(parts, null!));
        Assert.Throws<ArgumentNullException>("exports", () => new JavaScriptAppDeclarationWriter(null!));
        Assert.Throws<ArgumentNullException>("exports", () =>
            new JavaScriptAppDeclarationWriter(new PageJavaScriptExportDeclarer(new PageJavaScriptExportParameterNamer())).Write(null!));
    }

    private static string Declare(params PageHostFile[] files) =>
        new CustomHostDeclarationWriter(new Parts()).Write([Add], files, false).ReplaceLineEndings("\n");

    private static (string Module, string Types) WriteFiles(string directory, Parts parts, ImmutableArray<WorkerJavaScriptExport> exports)
    {
        var bundle = Path.Combine(directory, "netwasm.host.mjs");
        var module = Path.Combine(directory, "site", "App.host.mjs");
        var types = Path.Combine(directory, "types", "App.host.d.mts");
        File.WriteAllText(bundle, "bundle");
        new CustomHostFileWriter(parts, parts, parts).Write(new(bundle, module, types, exports, [Names]));
        return (File.ReadAllText(module), File.ReadAllText(types));
    }

    private static (NetWasmWriteCustomHostTask Task, RecordingEngine Engine) Task(NetWasmWriteCustomHostTask task)
    {
        var engine = new RecordingEngine();
        task.BuildEngine = engine;
        task.BundlePath = "netwasm.host.mjs";
        task.OutputPath = "App.host.mjs";
        task.DeclarationPath = "App.host.d.mts";
        task.Exports = [Item(("Name", "Add"), ("Parameters", "[\"i32\"]"), ("Result", "i32"))];
        task.PublishedFiles =
        [
            Item(("RelativePath", "App.wasm"), ("Role", "application"), ("Sha256", "00"), ("Size", "1")),
            Item(("RelativePath", Names.Name), ("Role", "type-symbols"), ("Sha256", Names.Sha256), ("Size", "12")),
        ];
        return (task, engine);
    }

    private static TaskItem Item(params (string Name, string Value)[] metadata)
    {
        var item = new TaskItem("item");
        foreach (var (name, value) in metadata) item.SetMetadata(name, value);
        return item;
    }

    // Every collaborator of the custom host's writers.
    private sealed class Parts :
        IJavaScriptExportValidator, ICustomHostModuleWriter, ICustomHostDeclarationWriter, IJavaScriptAppDeclarationWriter,
        ICustomHostFileWriter
    {
        public bool Rejects { get; init; }
        public string[] Validated { get; private set; } = [];
        public CustomHostRequest? Request { get; private set; }

        void IJavaScriptExportValidator.Validate(IEnumerable<WorkerJavaScriptExport> exports)
        {
            if (Rejects) throw new ArgumentException("rejected");
            Validated = [.. exports.Select(export => export.Name)];
        }

        string ICustomHostModuleWriter.Write(string bundle, IReadOnlyList<WorkerJavaScriptExport> exports, IReadOnlyList<PageHostFile> files) =>
            bundle + ";" + Describe(exports, files);

        string ICustomHostDeclarationWriter.Write(
            IReadOnlyList<WorkerJavaScriptExport> exports, IReadOnlyList<PageHostFile> files, bool fileMounts) =>
            (fileMounts ? "mounts;" : "") + Describe(exports, files);

        string IJavaScriptAppDeclarationWriter.Write(IEnumerable<WorkerJavaScriptExport> exports) => "the app\n";

        void ICustomHostFileWriter.Write(CustomHostRequest request) => Request = request;

        private static string Describe(IReadOnlyList<WorkerJavaScriptExport> exports, IReadOnlyList<PageHostFile> files) =>
            string.Join(',', exports.Select(export => export.Name)) + ";" + string.Join(',', files.Select(file => file.Name)) + "\r\n";
    }

    private sealed class RecordingEngine : IBuildEngine
    {
        public List<string> Errors { get; } = [];
        public bool ContinueOnError => false;
        public int LineNumberOfTaskNode => 0;
        public int ColumnNumberOfTaskNode => 0;
        public string ProjectFileOfTaskNode => string.Empty;
        public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e.Message ?? string.Empty);
        public void LogWarningEvent(BuildWarningEventArgs e) { }
        public void LogMessageEvent(BuildMessageEventArgs e) { }
        public void LogCustomEvent(CustomBuildEventArgs e) { }
        public bool BuildProjectFile(
            string projectFileName, string[] targetNames, System.Collections.IDictionary globalProperties,
            System.Collections.IDictionary targetOutputs) => true;
    }
}
