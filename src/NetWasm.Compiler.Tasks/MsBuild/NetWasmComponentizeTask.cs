// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Debugging;
using NetWasm.Compiler.ComponentModel.Node;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tasks.ComponentModel;
using NetWasm.Compiler.Tasks.Compilation;
using NetWasm.Compiler.Tasks.Composition;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Compiler.Tasks.MsBuild;

public sealed class NetWasmComponentizeTask : Microsoft.Build.Utilities.Task
{
    private readonly IComponentBuildSessionFactory _sessions;
    private readonly IComponentManifestInputsReader _manifestInputs;
    private readonly IComponentWitWorldSelector _witWorlds;
    private readonly IComponentManifestWriter _manifests;
    private readonly IManagedEntryPointReader _entryPoints;
    private readonly IManagedInliningHintsParser _inlineHints;

    public NetWasmComponentizeTask()
        : this(
            CompilerTaskComposition.CreateComponentBuildSessionFactory(),
            CompilerTaskComposition.CreateComponentManifestInputsReader(),
            CompilerTaskComposition.CreateComponentWitWorldSelector(),
            CompilerTaskComposition.CreateComponentManifestWriter(),
            CompilerTaskComposition.CreateManagedEntryPointReader(), new ManagedInliningHintsParser())
    {
    }

    internal NetWasmComponentizeTask(
        IComponentBuildSessionFactory sessions,
        IComponentManifestInputsReader manifestInputs,
        IComponentWitWorldSelector witWorlds,
        IComponentManifestWriter manifests,
        IManagedEntryPointReader entryPoints,
        IManagedInliningHintsParser inlineHints)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _manifestInputs = manifestInputs ??
            throw new ArgumentNullException(nameof(manifestInputs));
        _witWorlds = witWorlds ?? throw new ArgumentNullException(nameof(witWorlds));
        _manifests = manifests ?? throw new ArgumentNullException(nameof(manifests));
        _entryPoints = entryPoints ?? throw new ArgumentNullException(nameof(entryPoints));
        _inlineHints = inlineHints ?? throw new ArgumentNullException(nameof(inlineHints));
    }

    [Required]
    public string InputAssemblyPath { get; set; } = string.Empty;

    [Required]
    public string CoreModulePath { get; set; } = string.Empty;

    // Every program has one but a barebones program, which has no runtime.
    public string RuntimeModulePath { get; set; } = string.Empty;

    [Required]
    public string WitPath { get; set; } = string.Empty;

    public string World { get; set; } = string.Empty;

    public bool CompileAsLibrary { get; set; }

    public ITaskItem[] WitWorldVariants { get; set; } = [];

    [Required]
    public string OutputPath { get; set; } = string.Empty;

    [Required]
    public string ComponentManifestPath { get; set; } = string.Empty;

    [Required]
    public string InteropManifestPath { get; set; } = string.Empty;

    [Required]
    public string WasmToolsNodePath { get; set; } = string.Empty;

    [Required]
    public string WasmToolsCommandPath { get; set; } = string.Empty;

    [Required]
    public string WasmToolsModulePath { get; set; } = string.Empty;

    // The host tools' native wasm-tools of the same release, run in place of the WASI one.
    public string NativeWasmToolsPath { get; set; } = string.Empty;

    [Required]
    public string BinaryenWasmOptPath { get; set; } = string.Empty;

    [Required]
    public string BinaryenWasmMergePath { get; set; } = string.Empty;

    [Required]
    public string BinaryenWasmCtorEvalPath { get; set; } = string.Empty;

    public string NativeBinaryenWasmOptPath { get; set; } = string.Empty;


    [Required]
    public string Target { get; set; } = string.Empty;

    public string JcoVersion { get; set; } = string.Empty;

    public string Preview3ShimVersion { get; set; } = string.Empty;

    public string Optimization { get; set; } = "Oz";
    public string ManagedInliningHints { get; set; } = "Auto";

    // Repeats wasm-opt's preset until the module stops shrinking.
    public bool OptimizerConverge { get; set; }

    // Whether functions that differ only in constants and call targets share one body: true or false overrides the
    // preset's choice; empty keeps it.
    public string OptimizerMergeSimilarFunctions { get; set; } = string.Empty;

    // Whether the core module may use relaxed SIMD.
    public bool RelaxedSimd { get; set; }

    // NetWasmMaxCpuCount: the most threads the native wasm-opt runs on; empty for one per core.
    public string MaxCpuCount { get; set; } = string.Empty;

    // A plain core module (OutputType CoreModule): the linked core module itself, without WASI,
    // and no component manifest.
    public bool PlainCoreModule { get; set; }

    // A barebones program's module, which nwc has finished: it is wrapped as it is, without a runtime module.
    public bool Barebones { get; set; }

    // true or false overrides the preset's choice; empty keeps it.
    public string OptimizerLowMemoryUnused { get; set; } = string.Empty;

    public bool StructuredDiagnostics { get; set; }

    // Debug information (NetWasmDebugInfo, on in Debug): the module's names for a debugger and trap backtraces, and
    // with the program's method symbols (written with managed stack traces on) DWARF lines that find relative source
    // documents in the source directory, the project's.
    public bool DebugInfo { get; set; }

    public string? MethodSymbolsPath { get; set; }

    public string? SourceDirectory { get; set; }

    [Output]
    public ITaskItem[] Components { get; private set; } = [];

    [Output]
    public string SelectedWitPath { get; private set; } = string.Empty;

    [Output]
    public string SelectedWorld { get; private set; } = string.Empty;

    public override bool Execute()
    {
        Components = [];
        SelectedWitPath = string.Empty;
        SelectedWorld = string.Empty;
        try
        {
            var componentTarget = Target switch
            {
                "wasm32" => ComponentTarget.Wasm32Wasi03,
                "wasm64" => ComponentTarget.Wasm64Wasi03,
                _ => throw new InvalidTaskInputException(
                    "The NetWasm component target must be wasm32 or wasm64."),
            };
            RequireRuntimeModule();
            var optimization = ParseOptimization();
            var optimizationOverrides = OptimizerOverridesParser.Apply(
                _inlineHints.Parse(ManagedInliningHints), OptimizerConverge, OptimizerLowMemoryUnused,
                OptimizerMergeSimilarFunctions, RelaxedSimd);
            var inputs = _manifestInputs.Read(new(
                InteropManifestPath,
                Target,
                NullIfEmpty(JcoVersion),
                NullIfEmpty(Preview3ShimVersion)));
            var wit = _witWorlds.Select(new(
                WitPath,
                NullIfEmpty(World),
                [.. WitWorldVariants.Select(CreateWitWorldVariant)],
                inputs.WitImports));
            SelectedWitPath = wit.Path;
            SelectedWorld = wit.World ?? string.Empty;
            var entryPoint = CompileAsLibrary ? null : _entryPoints.Read(InputAssemblyPath);
            using var session = _sessions.Create(
                CreateWasmToolsCommand(),
                CreateBinaryenConfiguration(),
                new MsBuildProgressLoggerProvider(Log),
                Barebones);
            var manifest = session.Build(new(
                CoreModulePath,
                NullIfEmpty(RuntimeModulePath),
                wit.Path,
                wit.World,
                OutputPath,
                componentTarget,
                inputs,
                entryPoint?.Abi,
                optimization,
                StructuredDiagnostics)
            {
                OptimizationOverrides = optimizationOverrides,
                PlainCoreModule = PlainCoreModule,
                DebugInformation = DebugInfo ? new(MethodSymbolsPath, SourceDirectory) : null,
            });
            if (!PlainCoreModule)
            {
                _manifests.Write(new(ComponentManifestPath, manifest));
            }
            Components = [CreateComponentItem(manifest)];
            return true;
        }
        catch (CompilerException exception)
        {
            Log.LogError(exception.Diagnostic.ToString());
            return false;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK021: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }

    // Without this the core module would go on unlinked.
    private void RequireRuntimeModule()
    {
        if (!Barebones && string.IsNullOrWhiteSpace(RuntimeModulePath))
            throw new InvalidTaskInputException(
                $"{nameof(RuntimeModulePath)} must name the runtime module. Only a barebones program has none.");
    }

    private ExternalToolCommand CreateWasmToolsCommand() =>
        CompilerTaskComposition.CreateWasmToolsCommand(
            WasmToolsNodePath,
            WasmToolsCommandPath,
            WasmToolsModulePath,
            NativeWasmToolsPath);

    private BinaryenToolRunnerConfiguration CreateBinaryenConfiguration() =>
        CompilerTaskComposition.CreateBinaryenConfiguration(
            WasmToolsNodePath,
            BinaryenWasmOptPath,
            BinaryenWasmMergePath,
            BinaryenWasmCtorEvalPath,
            NullIfEmpty(NativeBinaryenWasmOptPath),
            MaxCpuCountParser.Parse(MaxCpuCount, Environment.ProcessorCount));

    private TaskItem CreateComponentItem(ComponentManifest manifest)
    {
        var item = LiteralItem.Of(Path.GetFullPath(OutputPath));
        item.SetText("Kind", PlainCoreModule ? "CoreModule" : "Component");
        item.SetText("MediaType", "application/wasm");
        item.SetText("WasmTarget", manifest.Target);
        item.SetText("WasiVersion", manifest.WasiVersion);
        item.SetText("World", manifest.World);
        return item;
    }

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;

    private FinalWasmOptimization ParseOptimization() =>
        FinalWasmOptimizationParser.Parse(Optimization);

    private static ComponentWitWorldVariant CreateWitWorldVariant(ITaskItem item) =>
        new(
            item.ItemSpec,
            NullIfEmpty(item.GetMetadata("World")),
            item.GetMetadata("ActivationInterfacePrefix"));
}
