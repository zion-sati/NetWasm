// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel.Debugging;
using NetWasm.Compiler.ComponentModel.Optimization;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Node;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Core.ManagedExecutables;
using NetWasm.Compiler.Tasks.ComponentModel;
using NetWasm.Compiler.Tasks.Compilation;
using NetWasm.Compiler.Tasks.MsBuild;

namespace NetWasm.Compiler.Tasks.Tests.MsBuild;

public sealed class NetWasmComponentizeTaskTests
{
    [Theory]
    [InlineData("Auto", ManagedInliningHints.Auto)]
    [InlineData("IgnoreAggressive", ManagedInliningHints.IgnoreAggressive)]
    [InlineData("Preserve", ManagedInliningHints.Preserve)]
    public void PassesHintOverrideToNormalBuildSession(string value, ManagedInliningHints expected)
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions, new RecordingManifestInputsReader(),
            new RecordingManifestWriter(), new RecordingEntryPointReader());
        task.ManagedInliningHints = value;
        Assert.True(task.Execute());
        Assert.Equal(expected, sessions.Session.Request!.OptimizationOverrides?.ManagedInliningHints ?? ManagedInliningHints.Auto);
    }

    // A barebones program has no runtime to name, and gets a session of its own.
    [Theory]
    [InlineData(true, "")]
    [InlineData(false, "runtime.wasm")]
    public void ASessionIsMadeForTheProgramsKind(bool barebones, string runtime)
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions, new RecordingManifestInputsReader(),
            new RecordingManifestWriter(), new RecordingEntryPointReader());
        task.Barebones = barebones;
        task.RuntimeModulePath = runtime;

        Assert.True(task.Execute());

        Assert.Equal(barebones, sessions.Barebones);
        Assert.Equal(NullIfEmpty(runtime), sessions.Session.Request!.RuntimeModulePath);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void AnOrdinaryProgramNeedsARuntimeModule(string runtime)
    {
        var sessions = new RecordingSessionFactory();
        var build = new RecordingBuildEngine();
        var task = CreateTask(sessions, new RecordingManifestInputsReader(),
            new RecordingManifestWriter(), new RecordingEntryPointReader());
        task.BuildEngine = build;
        task.RuntimeModulePath = runtime;

        Assert.False(task.Execute());

        Assert.Equal(
            "NWSDK021: RuntimeModulePath must name the runtime module. Only a barebones program has none.",
            Assert.Single(build.Errors));
        Assert.Null(sessions.WasmToolsCommand);
        Assert.Empty(task.Components);
    }

    // The optimizer converges only where a project opts in, with or without a hint override.
    [Theory]
    [InlineData("Auto", false)]
    [InlineData("Auto", true)]
    [InlineData("Preserve", true)]
    public void PassesTheOptimizersConvergenceToTheLinkSession(string hints, bool converge)
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions, new RecordingManifestInputsReader(),
            new RecordingManifestWriter(), new RecordingEntryPointReader());
        task.ManagedInliningHints = hints;
        task.OptimizerConverge = converge;
        Assert.True(task.Execute());
        Assert.Equal(converge, sessions.Session.Request!.OptimizationOverrides?.Converge ?? false);
        Assert.IsType<MsBuildProgressLoggerProvider>(sessions.Progress);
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
        var task = CreateTask(sessions, new RecordingManifestInputsReader(),
            new RecordingManifestWriter(), new RecordingEntryPointReader());
        task.DebugInfo = debug;
        task.MethodSymbolsPath = "app.wasm.method-symbols";
        task.SourceDirectory = "/project";
        Assert.True(task.Execute());
        Assert.Equal(debug ? new WasmDebugInformation("app.wasm.method-symbols", "/project") : null,
            sessions.Session.Request!.DebugInformation);
    }

    // Relaxed SIMD is allowed in the core module only where a project opts in.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void PassesRelaxedSimdToTheLinkSession(bool relaxed)
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions, new RecordingManifestInputsReader(),
            new RecordingManifestWriter(), new RecordingEntryPointReader());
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
        var task = CreateTask(sessions, new RecordingManifestInputsReader(),
            new RecordingManifestWriter(), new RecordingEntryPointReader());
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
        var task = CreateTask(sessions, new RecordingManifestInputsReader(),
            new RecordingManifestWriter(), new RecordingEntryPointReader());
        task.OptimizerLowMemoryUnused = value;
        Assert.True(task.Execute());
        Assert.Equal(expected, sessions.Session.Request!.OptimizationOverrides?.LowMemoryUnused);
    }

    // One core is below every machine's count but a single-core one's.
    [Fact]
    public void PassesTheCoreLimitToTheOptimizer()
    {
        var sessions = new RecordingSessionFactory();
        var task = CreateTask(sessions, new RecordingManifestInputsReader(),
            new RecordingManifestWriter(), new RecordingEntryPointReader());
        task.MaxCpuCount = "1";
        Assert.True(task.Execute());
        Assert.Equal(Environment.ProcessorCount > 1 ? 1 : (int?)null, sessions.BinaryenConfiguration!.MaximumThreads);

        task.MaxCpuCount = string.Empty;
        Assert.True(task.Execute());
        Assert.Null(sessions.BinaryenConfiguration.MaximumThreads);
    }

    [Fact]
    public void AnInvalidLowMemoryChoiceFailsBeforeCreatingSession()
    {
        var sessions = new RecordingSessionFactory();
        var build = new RecordingBuildEngine();
        var task = CreateTask(sessions, new RecordingManifestInputsReader(),
            new RecordingManifestWriter(), new RecordingEntryPointReader());
        task.OptimizerLowMemoryUnused = "sometimes";
        task.BuildEngine = build;
        Assert.False(task.Execute());
        Assert.Null(sessions.WasmToolsCommand);
        Assert.Empty(task.Components);
        Assert.Contains("NetWasmOptimizerLowMemoryUnused must be true, false or empty.", Assert.Single(build.Errors));
    }

    [Fact]
    public void InvalidHintsFailBeforeCreatingSession()
    {
        var sessions = new RecordingSessionFactory();
        var build = new RecordingBuildEngine();
        var task = CreateTask(sessions, new RecordingManifestInputsReader(),
            new RecordingManifestWriter(), new RecordingEntryPointReader());
        task.ManagedInliningHints = "invalid";
        task.BuildEngine = build;
        Assert.False(task.Execute());
        Assert.Null(sessions.WasmToolsCommand);
        Assert.Empty(task.Components);
        Assert.Single(build.Errors);
    }

    [Theory]
    [InlineData("wasm32", "wasm32", "", "", "")]
    [InlineData("wasm64", "wasm64", "command", "1.28.1", "0.20.1")]
    public void ExecutesEveryTargetWidthThroughInjectedCapabilities(
        string target,
        string expectedWidth,
        string world,
        string jco,
        string shim)
    {
        var sessions = new RecordingSessionFactory();
        var inputs = new RecordingManifestInputsReader();
        var manifests = new RecordingManifestWriter();
        var entries = new RecordingEntryPointReader();
        var task = CreateTask(sessions, inputs, manifests, entries);
        task.Target = target;
        task.World = world;
        task.JcoVersion = jco;
        task.Preview3ShimVersion = shim;
        task.Optimization = "None";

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
        Assert.Equal(expectedWidth, sessions.Session.Request!.Target.Width);
        Assert.Equal(NullIfEmpty(world), sessions.Session.Request.World);
        Assert.Equal("app.wasm", sessions.Session.Request.CoreModulePath);
        Assert.Equal("runtime.wasm", sessions.Session.Request.RuntimeModulePath);
        Assert.Equal("interop.json", inputs.Request!.InteropManifestPath);
        Assert.Equal(NullIfEmpty(jco), inputs.Request.JcoVersion);
        Assert.Equal(NullIfEmpty(shim), inputs.Request.Preview3ShimVersion);
        Assert.Equal("app.dll", entries.Path);
        Assert.Equal(FinalWasmOptimization.None, sessions.Session.Request.Optimization);
        Assert.True(sessions.Session.IsDisposed);
        Assert.Same(sessions.Session.Manifest, manifests.Request!.Manifest);
        var component = Assert.Single(task.Components);
        Assert.Equal("Component", component.GetMetadata("Kind"));
        Assert.Equal(expectedWidth, component.GetMetadata("WasmTarget"));
        Assert.Equal("0.3", component.GetMetadata("WasiVersion"));
    }

    // A plain core module is the linked core module: no component manifest is written.
    [Fact]
    public void APlainCoreModuleWritesNoManifest()
    {
        var sessions = new RecordingSessionFactory();
        var manifests = new RecordingManifestWriter();
        var task = CreateTask(sessions, new RecordingManifestInputsReader(), manifests, new RecordingEntryPointReader());
        task.World = "plugin";
        task.CompileAsLibrary = true;
        task.PlainCoreModule = true;

        Assert.True(task.Execute());

        Assert.True(sessions.Session.Request!.PlainCoreModule);
        Assert.Null(manifests.Request);
        Assert.Equal("CoreModule", Assert.Single(task.Components).GetMetadata("Kind"));
    }

    [Theory]
    [InlineData("wasm32")]
    [InlineData("wasm64")]
    public void LibraryComponentDoesNotRequireManagedExecutableMetadata(string target)
    {
        var sessions = new RecordingSessionFactory();
        var inputs = new RecordingManifestInputsReader();
        var manifests = new RecordingManifestWriter();
        var entries = new RecordingEntryPointReader();
        var task = CreateTask(sessions, inputs, manifests, entries);
        task.Target = target;
        task.World = "worker";
        task.CompileAsLibrary = true;
        task.Optimization = "None";

        Assert.True(task.Execute());

        Assert.Null(entries.Path);
        var request = Assert.IsType<ComponentBuildRequest>(sessions.Session.Request);
        Assert.Null(request.ManagedExecutableEntryPoint);
        Assert.Equal(target, request.Target.Width);
        Assert.Equal("worker", request.World);
        Assert.Equal("app.wasm", request.CoreModulePath);
        Assert.Equal(FinalWasmOptimization.None, request.Optimization);
        Assert.True(sessions.Session.IsDisposed);
        Assert.Same(sessions.Session.Manifest, manifests.Request!.Manifest);
        Assert.Single(task.Components);
    }

    [Fact]
    public void ReportsComponentDiagnosticAndDisposesSession()
    {
        var sessions = new RecordingSessionFactory
        {
            Exception = new CompilerException(new(
                DiagnosticCode.ComponentToolchain,
                "component boundary")),
        };
        var build = new RecordingBuildEngine();
        var task = CreateTask(
            sessions,
            new RecordingManifestInputsReader(),
            new RecordingManifestWriter(),
            new RecordingEntryPointReader());
        task.BuildEngine = build;

        Assert.False(task.Execute());
        Assert.Empty(task.Components);
        Assert.True(sessions.Session.IsDisposed);
        Assert.Single(build.Errors);
        Assert.Contains("NW1010", build.Errors[0], StringComparison.Ordinal);
    }

    [Fact]
    public void ReportsInvalidTargetWithoutCreatingSession()
    {
        var sessions = new RecordingSessionFactory();
        var build = new RecordingBuildEngine();
        var task = CreateTask(
            sessions,
            new RecordingManifestInputsReader(),
            new RecordingManifestWriter(),
            new RecordingEntryPointReader());
        task.Target = "unknown";
        task.BuildEngine = build;

        Assert.False(task.Execute());
        Assert.Null(sessions.WasmToolsCommand);
        Assert.Null(sessions.BinaryenConfiguration);
        Assert.Single(build.Errors);
        Assert.Contains("NWSDK021", build.Errors[0], StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("Speed")]
    [InlineData("Size")]
    public void ReportsInvalidOptimizationWithoutCreatingSession(string optimization)
    {
        var sessions = new RecordingSessionFactory();
        var build = new RecordingBuildEngine();
        var task = CreateTask(
            sessions,
            new RecordingManifestInputsReader(),
            new RecordingManifestWriter(),
            new RecordingEntryPointReader());
        task.Optimization = optimization;
        task.BuildEngine = build;

        Assert.False(task.Execute());
        Assert.Null(sessions.WasmToolsCommand);
        Assert.Null(sessions.BinaryenConfiguration);
        Assert.Contains("NWSDK021", Assert.Single(build.Errors), StringComparison.Ordinal);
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
        var task = CreateTask(sessions, new RecordingManifestInputsReader(),
            new RecordingManifestWriter(), new RecordingEntryPointReader());
        task.Optimization = value;

        Assert.True(task.Execute());
        Assert.Equal(expected, sessions.Session.Request?.Optimization);
    }

    [Fact]
    public void ConstructorsRejectMissingCapabilitiesAndComposeDefaults()
    {
        var sessions = new RecordingSessionFactory();
        var inputs = new RecordingManifestInputsReader();
        var manifests = new RecordingManifestWriter();
        var entries = new RecordingEntryPointReader();

        Assert.Throws<ArgumentNullException>(() =>
            new NetWasmComponentizeTask(
                null!, inputs, new ComponentWitWorldSelector(), manifests, entries, new ManagedInliningHintsParser()));
        Assert.Throws<ArgumentNullException>(() =>
            new NetWasmComponentizeTask(
                sessions, null!, new ComponentWitWorldSelector(), manifests, entries, new ManagedInliningHintsParser()));
        Assert.Throws<ArgumentNullException>(() =>
            new NetWasmComponentizeTask(sessions, inputs, null!, manifests, entries, new ManagedInliningHintsParser()));
        Assert.Throws<ArgumentNullException>(() =>
            new NetWasmComponentizeTask(
                sessions, inputs, new ComponentWitWorldSelector(), null!, entries, new ManagedInliningHintsParser()));
        Assert.Throws<ArgumentNullException>(() =>
            new NetWasmComponentizeTask(
                sessions, inputs, new ComponentWitWorldSelector(), manifests, null!, new ManagedInliningHintsParser()));
        Assert.NotNull(new NetWasmComponentizeTask());
        Assert.Throws<ArgumentNullException>(() =>
            new NetWasmComponentizeTask(sessions, inputs, new ComponentWitWorldSelector(), manifests, entries, null!));
    }

    [Fact]
    public void SelectsReachableCapabilityWorldVariant()
    {
        var sessions = new RecordingSessionFactory();
        var inputs = new RecordingManifestInputsReader
        {
            Result = new ComponentManifestInputs(
                ComponentJavaScriptBoundary.Empty,
                ComponentAdapterVersions.None) with
            {
                WitImports =
                [
                    new HostInteropWitImport(
                        "wasi:http/outgoing-handler@0.2.11",
                        "handle"),
                ],
            },
        };
        var task = CreateTask(
            sessions,
            inputs,
            new RecordingManifestWriter(),
            new RecordingEntryPointReader());
        var variant = new TaskItem("http-command.wit");
        variant.SetMetadata("World", "http-command");
        variant.SetMetadata("ActivationInterfacePrefix", "wasi:http/");
        task.WitWorldVariants = [variant];

        Assert.True(task.Execute());

        Assert.Equal("http-command.wit", sessions.Session.Request!.WitPath);
        Assert.Equal("http-command", sessions.Session.Request.World);
        Assert.Equal("http-command.wit", task.SelectedWitPath);
        Assert.Equal("http-command", task.SelectedWorld);
    }

    private static NetWasmComponentizeTask CreateTask(
        IComponentBuildSessionFactory sessions,
        IComponentManifestInputsReader inputs,
        IComponentManifestWriter manifests,
        IManagedEntryPointReader entries) => new(
            sessions,
            inputs,
            new ComponentWitWorldSelector(),
            manifests,
            entries, new ManagedInliningHintsParser())
        {
            InputAssemblyPath = "app.dll",
            CoreModulePath = "app.wasm",
            RuntimeModulePath = "runtime.wasm",
            WitPath = "command.wit",
            World = "command",
            OutputPath = "component.wasm",
            ComponentManifestPath = "component.json",
            InteropManifestPath = "interop.json",
            WasmToolsNodePath = "node",
            WasmToolsCommandPath = "run-wasm-tools.mjs",
            WasmToolsModulePath = "wasm-tools.wasm",
            BinaryenWasmOptPath = "wasm-opt",
            BinaryenWasmMergePath = "wasm-merge",
            BinaryenWasmCtorEvalPath = "wasm-ctor-eval",
            NativeBinaryenWasmOptPath = Path.GetFullPath("native-wasm-opt"),
            Target = "wasm32",
        };

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrEmpty(value) ? null : value;

    private sealed class RecordingSessionFactory : IComponentBuildSessionFactory
    {
        public Exception? Exception { get; init; }
        public ExternalToolCommand? WasmToolsCommand { get; private set; }
        public BinaryenToolRunnerConfiguration? BinaryenConfiguration { get; private set; }
        public RecordingSession Session { get; private set; } = new();
        public bool Barebones { get; private set; }

        public NetWasm.Extensions.Logging.ILoggerProvider? Progress { get; private set; }

        public IComponentBuildSession Create(
            ExternalToolCommand wasmToolsCommand,
            BinaryenToolRunnerConfiguration binaryenConfiguration,
            NetWasm.Extensions.Logging.ILoggerProvider progress,
            bool barebones)
        {
            Barebones = barebones;
            Progress = progress;
            WasmToolsCommand = wasmToolsCommand;
            BinaryenConfiguration = binaryenConfiguration;
            Session = new() { Exception = Exception };
            return Session;
        }
    }

    private sealed class RecordingSession : IComponentBuildSession
    {
        public Exception? Exception { get; init; }
        public ComponentBuildRequest? Request { get; private set; }
        public bool IsDisposed { get; private set; }
        public ComponentManifest Manifest { get; private set; } = CreateManifest("wasm32");

        public ComponentManifest Build(ComponentBuildRequest request)
        {
            Request = request;
            if (Exception is not null)
            {
                throw Exception;
            }

            Manifest = CreateManifest(request.Target.Width);
            return Manifest;
        }

        public void Dispose() => IsDisposed = true;
    }

    private sealed class RecordingManifestInputsReader : IComponentManifestInputsReader
    {
        public ComponentManifestInputsRequest? Request { get; private set; }
        public ComponentManifestInputs Result { get; init; } =
            new(ComponentJavaScriptBoundary.Empty, ComponentAdapterVersions.None);

        public ComponentManifestInputs Read(ComponentManifestInputsRequest request)
        {
            Request = request;
            return Result;
        }
    }

    private sealed class RecordingManifestWriter : IComponentManifestWriter
    {
        public ComponentManifestWriteRequest? Request { get; private set; }

        public void Write(ComponentManifestWriteRequest request) => Request = request;
    }

    private sealed class RecordingEntryPointReader : IManagedEntryPointReader
    {
        public string? Path { get; private set; }

        public ManagedEntryPoint Read(string assemblyPath)
        {
            Path = assemblyPath;
            return new(
                "Program",
                "Main",
                0x06000001,
                new(
                    ManagedExecutableParameterShape.StringArray,
                    ManagedExecutableReturnShape.ExitCode));
        }
    }

    private sealed class RecordingBuildEngine : IBuildEngine
    {
        public List<string> Errors { get; } = [];
        public bool ContinueOnError => false;
        public int LineNumberOfTaskNode => 0;
        public int ColumnNumberOfTaskNode => 0;
        public string ProjectFileOfTaskNode => string.Empty;
        public void LogErrorEvent(BuildErrorEventArgs e) =>
            Errors.Add(e.Message ?? string.Empty);
        public void LogWarningEvent(BuildWarningEventArgs e) { }
        public void LogMessageEvent(BuildMessageEventArgs e) { }
        public void LogCustomEvent(CustomBuildEventArgs e) { }
        public bool BuildProjectFile(
            string projectFileName,
            string[] targetNames,
            System.Collections.IDictionary globalProperties,
            System.Collections.IDictionary targetOutputs) => true;
    }

    private static ComponentManifest CreateManifest(string target) => new(
        1,
        "wasi:cli@0.2.11",
        "command",
        target,
        "0.3",
        "utf8",
        "digest",
        "wasm-tools",
        [],
        [],
        [],
        []);
}
