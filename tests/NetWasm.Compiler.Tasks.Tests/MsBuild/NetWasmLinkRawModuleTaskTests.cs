// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Debugging;
using NetWasm.Compiler.ComponentModel.Optimization;
using Microsoft.Build.Framework;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Node;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tasks.ComponentModel;
using NetWasm.Compiler.Tasks.MsBuild;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

public sealed class NetWasmLinkRawModuleTaskTests
{
    [Theory]
    [InlineData("Auto", ManagedInliningHints.Auto)]
    [InlineData("IgnoreAggressive", ManagedInliningHints.IgnoreAggressive)]
    [InlineData("Preserve", ManagedInliningHints.Preserve)]
    public void PassesHintOverrideToNormalLinkSession(string value, ManagedInliningHints expected)
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions);
        task.ManagedInliningHints = value;
        Assert.True(task.Execute());
        Assert.Equal(expected, sessions.Session.Request!.OptimizationOverrides?.ManagedInliningHints ?? ManagedInliningHints.Auto);
    }

    // The optimizer converges only where a project opts in, with or without a hint override.
    [Theory]
    [InlineData("Auto", false)]
    [InlineData("Auto", true)]
    [InlineData("Preserve", true)]
    public void PassesTheOptimizersConvergenceToTheLinkSession(string hints, bool converge)
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions);
        task.ManagedInliningHints = hints;
        task.OptimizerConverge = converge;
        Assert.True(task.Execute());
        Assert.Equal(converge, sessions.Session.Request!.OptimizationOverrides?.Converge ?? false);
        Assert.Equal(hints == "Preserve" ? ManagedInliningHints.Preserve : ManagedInliningHints.Auto,
            sessions.Session.Request.OptimizationOverrides?.ManagedInliningHints ?? ManagedInliningHints.Auto);
    }

    // A debug link names the method symbols and the sources its DWARF describes; any other link carries neither.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PassesTheDebugInformationToTheLinkSession(bool debug)
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions);
        task.DebugInfo = debug;
        task.MethodSymbolsPath = "app.wasm.method-symbols";
        task.SourceDirectory = "/project";
        Assert.True(task.Execute());
        Assert.Equal(debug ? new WasmDebugInformation("app.wasm.method-symbols", "/project") : null,
            sessions.Session.Request!.DebugInformation);
    }

    // Only a module that gets a host of its own has an interface id.
    [Fact]
    public void PassesTheHostTheModuleGetsToTheLinkSession()
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions);
        task.InteropManifestPath = "interop.json";
        Assert.True(task.Execute());
        Assert.Null(sessions.Session.Request!.HostInterface);
        task.HostVersion = "1.0";
        Assert.True(task.Execute());
        Assert.Equal(new("interop.json", "1.0"), sessions.Session.Request!.HostInterface);
    }

    // Relaxed SIMD is allowed in the core module only where a project opts in.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PassesRelaxedSimdToTheLinkSession(bool relaxed)
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions);
        task.RelaxedSimd = relaxed;
        Assert.True(task.Execute());
        Assert.Equal(relaxed, sessions.Session.Request!.OptimizationOverrides?.RelaxedSimd ?? false);
    }

    // Empty leaves the merge of similar functions to the preset; true or false overrides it.
    [Theory]
    [InlineData("", null)]
    [InlineData("true", true)]
    [InlineData("False", false)]
    public void PassesTheChoiceOfMergingSimilarFunctionsToTheLinkSession(string value, bool? merge)
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions);
        task.OptimizerMergeSimilarFunctions = value;
        Assert.True(task.Execute());
        Assert.Equal(merge, sessions.Session.Request!.OptimizationOverrides?.MergeSimilarFunctions);
    }

    // Empty leaves the low-memory choice to the preset; true or false overrides it.
    [Theory]
    [InlineData("", null)]
    [InlineData("true", true)]
    [InlineData("False", false)]
    public void PassesTheLowMemoryChoiceToTheLinkSession(string value, bool? expected)
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions);
        task.OptimizerLowMemoryUnused = value;
        Assert.True(task.Execute());
        Assert.Equal(expected, sessions.Session.Request!.OptimizationOverrides?.LowMemoryUnused);
    }

    [Fact]
    public void AnInvalidMergeChoiceNamesItsProperty()
    {
        var build = new RecordingBuildEngine();
        var task = CreateTask(new RecordingSessionFactory());
        task.OptimizerMergeSimilarFunctions = "sometimes";
        task.BuildEngine = build;

        Assert.False(task.Execute());
        Assert.Contains("NetWasmOptimizerMergeSimilarFunctions must be true, false or empty.", Assert.Single(build.Errors));
    }

    [Fact]
    public void AnInvalidLowMemoryChoiceFailsBeforeCreatingSession()
    {
        var sessions = new RecordingSessionFactory();
        var build = new RecordingBuildEngine();
        var task = CreateTask(sessions);
        task.OptimizerLowMemoryUnused = "sometimes";
        task.BuildEngine = build;
        Assert.False(task.Execute());
        Assert.Null(sessions.WasmToolsCommand);
        Assert.Empty(task.Modules);
        Assert.Contains("NetWasmOptimizerLowMemoryUnused must be true, false or empty.", Assert.Single(build.Errors));
    }

    // One core is below every machine's count but a single-core one's.
    [Fact]
    public void PassesTheCoreLimitToTheOptimizer()
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions);
        task.MaxCpuCount = "1";
        Assert.True(task.Execute());
        Assert.Equal(Environment.ProcessorCount > 1 ? 1 : (int?)null, sessions.BinaryenConfiguration!.MaximumThreads);

        task.MaxCpuCount = string.Empty;
        Assert.True(task.Execute());
        Assert.Null(sessions.BinaryenConfiguration.MaximumThreads);
    }

    [Fact]
    public void InvalidHintsFailBeforeCreatingSession()
    {
        var sessions = new RecordingSessionFactory();
        var build = new RecordingBuildEngine();
        var task = CreateTask(sessions);
        task.ManagedInliningHints = "invalid";
        task.BuildEngine = build;
        Assert.False(task.Execute());
        Assert.Null(sessions.WasmToolsCommand);
        Assert.Empty(task.Modules);
        Assert.Single(build.Errors);
    }

    [Theory]
    [InlineData("wasm32", "wasm32")]
    [InlineData("wasm64", "wasm64")]
    public void LinksEveryTargetWidthThroughInjectedCapability(
        string target,
        string expectedWidth)
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions);
        task.Target = target;
        task.Optimization = "None";
        task.InternalRuntimeExports = "wire metadata";
        task.InternalApplicationExports = "application metadata";

        Assert.True(task.Execute());

        Assert.Equal("node", sessions.WasmToolsCommand?.Executable);
        Assert.Equal(
            [
                "--disable-warning=ExperimentalWarning",
                "run-wasm-tools.mjs",
                "wasm-tools.wasm",
            ],
            sessions.WasmToolsCommand?.ArgumentPrefix);
        Assert.Equal("node", sessions.BinaryenConfiguration?.NodePath);
        Assert.IsType<MsBuildProgressLoggerProvider>(sessions.Progress);
        Assert.Equal(
            [
                new BinaryenToolScript(BinaryenToolIds.WasmOpt, "wasm-opt"),
                new BinaryenToolScript(BinaryenToolIds.WasmMerge, "wasm-merge"),
                new BinaryenToolScript(BinaryenToolIds.WasmCtorEval, "wasm-ctor-eval"),
            ],
            sessions.BinaryenConfiguration?.Scripts);
        Assert.Equal(
            [
                new BinaryenNativeTool(BinaryenToolIds.WasmOpt,
                    Path.GetFullPath("native-wasm-opt")),
            ],
            sessions.BinaryenConfiguration?.NativeTools);
        Assert.Equal("app.core.wasm", sessions.Session.Request!.ApplicationModulePath);
        Assert.Equal("runtime.wasm", sessions.Session.Request.RuntimeModulePath);
        Assert.Equal("linked.wasm", sessions.Session.Request.OutputPath);
        Assert.Equal(expectedWidth, sessions.Session.Request.Target.Width);
        Assert.Equal(FinalWasmOptimization.None, sessions.Session.Request.Optimization);
        Assert.Equal([new WasmInternalExport("native", 0)], sessions.Session.Request.InternalRuntimeExports.ToArray());
        Assert.Equal(
            [new WasmInternalExport("callback", 0)],
            sessions.Session.Request.InternalApplicationExports.ToArray());
        Assert.True(sessions.Session.IsDisposed);
        var module = Assert.Single(task.Modules);
        Assert.Equal("RawModule", module.GetMetadata("Kind"));
        Assert.Equal(expectedWidth, module.GetMetadata("WasmTarget"));
        Assert.Equal("0.2", module.GetMetadata("WasiVersion"));
    }

    [Fact]
    public void ReportsCompilerDiagnosticAndDisposesSession()
    {
        var sessions = new RecordingSessionFactory
        {
            Exception = new CompilerException(new(
                DiagnosticCode.ComponentToolchain,
                "link failed")),
        };
        var build = new RecordingBuildEngine();
        var task = CreateTask(sessions);
        task.BuildEngine = build;

        Assert.False(task.Execute());
        Assert.Empty(task.Modules);
        Assert.True(sessions.Session.IsDisposed);
        Assert.Contains("NW1010", Assert.Single(build.Errors), StringComparison.Ordinal);
    }

    [Fact]
    public void RejectsInvalidTargetBeforeCreatingSession()
    {
        var sessions = new RecordingSessionFactory();
        var build = new RecordingBuildEngine();
        var task = CreateTask(sessions);
        task.Target = "unknown";
        task.BuildEngine = build;

        Assert.False(task.Execute());
        Assert.Empty(task.Modules);
        Assert.Null(sessions.WasmToolsCommand);
        Assert.Null(sessions.BinaryenConfiguration);
        Assert.Contains("NWSDK026", Assert.Single(build.Errors), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Speed")]
    [InlineData("Size")]
    public void RejectsInvalidOptimizationBeforeCreatingSession(string optimization)
    {
        var sessions = new RecordingSessionFactory();
        var build = new RecordingBuildEngine();
        var task = CreateTask(sessions);
        task.Optimization = optimization;
        task.BuildEngine = build;

        Assert.False(task.Execute());
        Assert.Empty(task.Modules);
        Assert.Null(sessions.WasmToolsCommand);
        Assert.Null(sessions.BinaryenConfiguration);
        Assert.Contains("NWSDK026", Assert.Single(build.Errors), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("None", FinalWasmOptimization.None)]
    [InlineData("O0", FinalWasmOptimization.O0)]
    [InlineData("O1", FinalWasmOptimization.O1)]
    [InlineData("O2", FinalWasmOptimization.O2)]
    [InlineData("O3", FinalWasmOptimization.O3)]
    [InlineData("Os", FinalWasmOptimization.Os)]
    [InlineData("Oz", FinalWasmOptimization.Oz)]
    public void CanonicalizesOptimizationProperty(
        string value,
        FinalWasmOptimization expected)
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions);
        task.Optimization = value;

        Assert.True(task.Execute());
        Assert.Equal(expected, sessions.Session.Request?.Optimization);
    }

    [Fact]
    public void ConstructorRejectsMissingCapabilityAndComposesDefaults()
    {
        Assert.Throws<ArgumentNullException>(() => new NetWasmLinkRawModuleTask(null!, new ExportReader(),
            new ManagedInliningHintsParser(), new LazyPieceListReader(), new StaleLazyPieceRemover()));
        Assert.Throws<ArgumentNullException>(() => new NetWasmLinkRawModuleTask(new RecordingSessionFactory(), null!,
            new ManagedInliningHintsParser(), new LazyPieceListReader(), new StaleLazyPieceRemover()));
        Assert.NotNull(new NetWasmLinkRawModuleTask());
        Assert.Throws<ArgumentNullException>(() => new NetWasmLinkRawModuleTask(new RecordingSessionFactory(), new ExportReader(),
            null!, new LazyPieceListReader(), new StaleLazyPieceRemover()));
        Assert.Throws<ArgumentNullException>(() => new NetWasmLinkRawModuleTask(new RecordingSessionFactory(), new ExportReader(),
            new ManagedInliningHintsParser(), null!, new StaleLazyPieceRemover()));
        Assert.Throws<ArgumentNullException>(() => new NetWasmLinkRawModuleTask(new RecordingSessionFactory(), new ExportReader(),
            new ManagedInliningHintsParser(), new LazyPieceListReader(), null!));
    }

    [Fact]
    public void UsesPortableBinaryenWhenNativeToolsAreUnavailable()
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions);
        task.NativeBinaryenWasmOptPath = " ";

        Assert.True(task.Execute());
        Assert.Empty(sessions.BinaryenConfiguration?.NativeTools ?? []);
    }

    // Code splitting: the pieces nwc listed beside the core module are linked beside the output, and pieces an
    // earlier link wrote that the list no longer names are removed. Each piece's size line says how many of its
    // functions stay in the main module, when any do.
    [Fact]
    public void LinksTheListedPiecesBesideTheOutputAndRemovesStaleOnes()
    {
        var directory = Directory.CreateTempSubdirectory("netwasm-pieces-");
        try
        {
            var core = Path.Combine(directory.FullName, "app.core.wasm");
            File.WriteAllText(core + ".lazy-pieces.json", """
                {"schemaVersion":1,"pieces":[
                  {"name":"editor","number":0,"fileName":"app.core.editor.piece.wasm","functions":3,"keptFunctions":0},
                  {"name":"reports","number":1,"fileName":"app.core.reports.piece.wasm","functions":2,"keptFunctions":4}]}
                """);
            var output = Path.Combine(directory.FullName, "App.wasm");
            // What the link wrote for the main module and each piece, which the recording session does not write.
            File.WriteAllBytes(output, [0, 97, 115, 109, 1, 0]);
            File.WriteAllBytes(Path.Combine(directory.FullName, "App.editor.lazy.wasm"), [0, 97, 115, 109]);
            File.WriteAllBytes(Path.Combine(directory.FullName, "App.reports.lazy.wasm"), [0, 97, 115, 109, 1]);
            var stale = Path.Combine(directory.FullName, "App.old.lazy.wasm");
            var unrelated = Path.Combine(directory.FullName, "Other.old.lazy.wasm");
            File.WriteAllBytes(stale, [0]);
            File.WriteAllBytes(unrelated, [0]);
            var sessions = new RecordingSessionFactory();
            var task = CreateTask(sessions);
            task.CoreModulePath = core;
            task.OutputPath = output;
            task.CodeSplitting = true;
            var build = new RecordingBuildEngine();
            task.BuildEngine = build;
            Assert.True(task.Execute());
            Assert.Equal(
                [
                    new RawModuleLinkPiece(Path.Combine(directory.FullName, "app.core.editor.piece.wasm"),
                        Path.Combine(directory.FullName, "App.editor.lazy.wasm")),
                    new RawModuleLinkPiece(Path.Combine(directory.FullName, "app.core.reports.piece.wasm"),
                        Path.Combine(directory.FullName, "App.reports.lazy.wasm")),
                ],
                sessions.Session.Request!.Pieces);
            Assert.False(File.Exists(stale));
            Assert.True(File.Exists(unrelated));
            Assert.Equal(
                [
                    "NetWasm code splitting: main module 6 bytes (App.wasm).",
                    "NetWasm code splitting: piece 'editor' 4 bytes (App.editor.lazy.wasm).",
                    "NetWasm code splitting: piece 'reports' 5 bytes (App.reports.lazy.wasm); 4 of its functions stay " +
                        "in the main module because they cannot move (the compiler's debug log names each and why).",
                ],
                build.Messages.Where(message => message.StartsWith("NetWasm code splitting:", StringComparison.Ordinal)));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    // A build that does not split reads no piece list and leaves the files beside its output alone.
    [Fact]
    public void WithoutSplittingNoPieceIsLinkedAndNoFileIsRemoved()
    {
        var directory = Directory.CreateTempSubdirectory("netwasm-pieces-");
        try
        {
            var core = Path.Combine(directory.FullName, "app.core.wasm");
            File.WriteAllText(core + ".lazy-pieces.json", "not read");
            var leftover = Path.Combine(directory.FullName, "App.old.lazy.wasm");
            File.WriteAllBytes(leftover, [0]);
            var sessions = new RecordingSessionFactory();
            var task = CreateTask(sessions);
            task.CoreModulePath = core;
            task.OutputPath = Path.Combine(directory.FullName, "App.wasm");
            Assert.True(task.Execute());
            Assert.Empty(sessions.Session.Request!.Pieces);
            Assert.True(File.Exists(leftover));
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    [Fact]
    public void WithoutAPieceListNoPieceIsLinked()
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions);
        task.CodeSplitting = true;
        Assert.True(task.Execute());
        Assert.Empty(sessions.Session.Request!.Pieces);
    }

    [Theory]
    [InlineData("""{"schemaVersion":2,"pieces":[]}""")]
    [InlineData("""{"schemaVersion":1,"pieces":[{"name":"Upper","number":0,"fileName":"app.core.Upper.piece.wasm","functions":1,"keptFunctions":0}]}""")]
    [InlineData("""{"schemaVersion":1,"pieces":[{"name":"x","number":0,"fileName":"../app.core.x.piece.wasm","functions":1,"keptFunctions":0}]}""")]
    [InlineData("""{"schemaVersion":1,"pieces":[{"name":"x","number":0,"fileName":"app.core.x.piece.wasm","functions":1}]}""")]
    [InlineData("""{"schemaVersion":1,"pieces":[{"name":"x","number":0,"fileName":"app.core.x.piece.wasm","functions":1,"keptFunctions":"2"}]}""")]
    public void AnInvalidPieceListFailsTheLink(string list)
    {
        var directory = Directory.CreateTempSubdirectory("netwasm-pieces-");
        try
        {
            var core = Path.Combine(directory.FullName, "app.core.wasm");
            File.WriteAllText(core + ".lazy-pieces.json", list);
            var sessions = new RecordingSessionFactory();
            var task = CreateTask(sessions);
            task.CoreModulePath = core;
            task.CodeSplitting = true;
            task.BuildEngine = new RecordingBuildEngine();
            Assert.False(task.Execute());
            Assert.Null(sessions.WasmToolsCommand);
        }
        finally
        {
            directory.Delete(recursive: true);
        }
    }

    private static NetWasmLinkRawModuleTask CreateTask(
        IRawModuleLinkSessionFactory sessions) => new(sessions, new ExportReader(), new ManagedInliningHintsParser(),
            new LazyPieceListReader(), new StaleLazyPieceRemover())
        {
            CoreModulePath = "app.core.wasm",
            RuntimeModulePath = "runtime.wasm",
            OutputPath = "linked.wasm",
            WasmToolsNodePath = "node",
            WasmToolsCommandPath = "run-wasm-tools.mjs",
            WasmToolsModulePath = "wasm-tools.wasm",
            BinaryenWasmOptPath = "wasm-opt",
            BinaryenWasmMergePath = "wasm-merge",
            BinaryenWasmCtorEvalPath = "wasm-ctor-eval",
            NativeBinaryenWasmOptPath = Path.GetFullPath("native-wasm-opt"),
            Target = "wasm32",
        };

    private sealed class ExportReader : IInternalRuntimeExportReader
    {
        public System.Collections.Immutable.ImmutableArray<WasmInternalExport> Read(string metadata) =>
            string.IsNullOrEmpty(metadata)
                ? []
                : [new(metadata == "application metadata" ? "callback" : "native", 0)];
    }

    private sealed class RecordingSessionFactory : IRawModuleLinkSessionFactory
    {
        public Exception? Exception { get; init; }
        public ExternalToolCommand? WasmToolsCommand { get; private set; }
        public BinaryenToolRunnerConfiguration? BinaryenConfiguration { get; private set; }
        public RecordingSession Session { get; private set; } = new();

        public NetWasm.Extensions.Logging.ILoggerProvider? Progress { get; private set; }

        public IRawModuleLinkSession Create(
            ExternalToolCommand wasmToolsCommand,
            BinaryenToolRunnerConfiguration binaryenConfiguration,
            NetWasm.Extensions.Logging.ILoggerProvider progress)
        {
            Progress = progress;
            WasmToolsCommand = wasmToolsCommand;
            BinaryenConfiguration = binaryenConfiguration;
            Session = new() { Exception = Exception };
            return Session;
        }
    }

    private sealed class RecordingSession : IRawModuleLinkSession
    {
        public Exception? Exception { get; init; }
        public RawModuleLinkRequest? Request { get; private set; }
        public bool IsDisposed { get; private set; }

        public void Link(RawModuleLinkRequest request)
        {
            Request = request;
            if (Exception is not null)
            {
                throw Exception;
            }
        }

        public void Dispose() => IsDisposed = true;
    }

    private sealed class RecordingBuildEngine : IBuildEngine
    {
        public List<string> Errors { get; } = [];
        public List<string> Messages { get; } = [];
        public bool ContinueOnError => false;
        public int LineNumberOfTaskNode => 0;
        public int ColumnNumberOfTaskNode => 0;
        public string ProjectFileOfTaskNode => string.Empty;
        public void LogErrorEvent(BuildErrorEventArgs e) =>
            Errors.Add(e.Message ?? string.Empty);
        public void LogWarningEvent(BuildWarningEventArgs e) { }
        public void LogMessageEvent(BuildMessageEventArgs e) => Messages.Add(e.Message ?? string.Empty);
        public void LogCustomEvent(CustomBuildEventArgs e) { }
        public bool BuildProjectFile(
            string projectFileName,
            string[] targetNames,
            System.Collections.IDictionary globalProperties,
            System.Collections.IDictionary targetOutputs) => true;
    }
}
