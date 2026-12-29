// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Debugging;
using NetWasm.Compiler.ComponentModel.Node;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ComponentModel.Raw;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tasks.ComponentModel;
using NetWasm.Compiler.Tasks.Composition;
using NetWasm.Hosting.Build.MsBuild;

namespace NetWasm.Compiler.Tasks.MsBuild;

public sealed class NetWasmLinkRawModuleTask : Microsoft.Build.Utilities.Task
{
    private readonly IRawModuleLinkSessionFactory _sessions;
    private readonly IInternalRuntimeExportReader _exports;
    private readonly IManagedInliningHintsParser _inlineHints;
    private readonly ILazyPieceListReader _pieceLists;
    private readonly IStaleLazyPieceRemover _stalePieces;

    public NetWasmLinkRawModuleTask()
        : this(CompilerTaskComposition.CreateRawModuleLinkSessionFactory(), CompilerTaskComposition.CreateInternalRuntimeExportReader(),
            new ManagedInliningHintsParser(), new LazyPieceListReader(), new StaleLazyPieceRemover())
    {
    }

    internal NetWasmLinkRawModuleTask(IRawModuleLinkSessionFactory sessions, IInternalRuntimeExportReader exports,
        IManagedInliningHintsParser inlineHints, ILazyPieceListReader pieceLists, IStaleLazyPieceRemover stalePieces)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _exports = exports ?? throw new ArgumentNullException(nameof(exports));
        _inlineHints = inlineHints ?? throw new ArgumentNullException(nameof(inlineHints));
        _pieceLists = pieceLists ?? throw new ArgumentNullException(nameof(pieceLists));
        _stalePieces = stalePieces ?? throw new ArgumentNullException(nameof(stalePieces));
    }

    [Required]
    public string CoreModulePath { get; set; } = string.Empty;

    [Required]
    public string RuntimeModulePath { get; set; } = string.Empty;

    [Required]
    public string OutputPath { get; set; } = string.Empty;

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

    public string Optimization { get; set; } = "Oz";
    public string ManagedInliningHints { get; set; } = "Auto";

    // NetWasmMaxCpuCount: the most threads the native wasm-opt runs on; empty for one per core.
    public string MaxCpuCount { get; set; } = string.Empty;

    // Repeats wasm-opt's preset until the module stops shrinking.
    public bool OptimizerConverge { get; set; }

    // Whether functions that differ only in constants and call targets share one body: true or false overrides the
    // preset's choice; empty keeps it.
    public string OptimizerMergeSimilarFunctions { get; set; } = string.Empty;

    // Whether the core module may use relaxed SIMD.
    public bool RelaxedSimd { get; set; }

    // Debug information (NetWasmDebugInfo, on in Debug): the module's names for a debugger and trap backtraces, and
    // with the program's method symbols (written with managed stack traces on) DWARF lines that find relative source
    // documents in the source directory, the project's.
    public bool DebugInfo { get; set; }

    public string? MethodSymbolsPath { get; set; }

    public string? SourceDirectory { get; set; }

    // true or false overrides the preset's choice; empty keeps it.
    public string OptimizerLowMemoryUnused { get; set; } = string.Empty;
    public string InternalRuntimeExports { get; set; } = string.Empty;
    public string InternalApplicationExports { get; set; } = string.Empty;

    // Code splitting (docs/code-splitting.md): link the pieces nwc listed beside the core module.
    public bool CodeSplitting { get; set; }

    // For a module that gets a JavaScript host of its own: the version of the host's code, and the program's interop.
    public string HostVersion { get; set; } = string.Empty;
    public string InteropManifestPath { get; set; } = string.Empty;

    [Output]
    public ITaskItem[] Modules { get; private set; } = [];

    public override bool Execute()
    {
        Modules = [];
        try
        {
            var componentTarget = Target switch
            {
                "wasm32" => ComponentTarget.Wasm32Wasi02,
                "wasm64" => ComponentTarget.Wasm64Wasi02,
                _ => throw new InvalidTaskInputException(
                    "The NetWasm raw-module target must be wasm32 or wasm64."),
            };
            var optimization = ParseOptimization();
            var optimizationOverrides = OptimizerOverridesParser.Apply(
                _inlineHints.Parse(ManagedInliningHints), OptimizerConverge, OptimizerLowMemoryUnused,
                OptimizerMergeSimilarFunctions, RelaxedSimd);
            var internalExports = _exports.Read(InternalRuntimeExports);
            var internalApplicationExports = _exports.Read(
                InternalApplicationExports);
            // Only a split build reads a piece list or touches pieces beside the output; Clean removes leftovers.
            var pieces = CodeSplitting ? _pieceLists.Read(CoreModulePath, OutputPath) : [];
            if (CodeSplitting) _stalePieces.Remove(OutputPath, pieces);
            using var session = _sessions.Create(
                CompilerTaskComposition.CreateWasmToolsCommand(
                    WasmToolsNodePath,
                    WasmToolsCommandPath,
                    WasmToolsModulePath,
                    NativeWasmToolsPath),
                CompilerTaskComposition.CreateBinaryenConfiguration(
                    WasmToolsNodePath,
                    BinaryenWasmOptPath,
                    BinaryenWasmMergePath,
                    BinaryenWasmCtorEvalPath,
                    NullIfEmpty(NativeBinaryenWasmOptPath),
                    MaxCpuCountParser.Parse(MaxCpuCount, Environment.ProcessorCount)),
                new MsBuildProgressLoggerProvider(Log));
            session.Link(new(
                CoreModulePath,
                RuntimeModulePath,
                OutputPath,
                componentTarget,
                optimization)
            {
                InternalRuntimeExports = internalExports,
                OptimizationOverrides = optimizationOverrides,
                InternalApplicationExports = internalApplicationExports,
                DebugInformation = DebugInfo ? new(MethodSymbolsPath, SourceDirectory) : null,
                HostInterface = HostVersion.Length == 0 ? null : new(InteropManifestPath, HostVersion),
                Pieces = [.. pieces.Select(piece => new RawModuleLinkPiece(piece.ModulePath, piece.OutputPath))],
            });
            Modules = [CreateModuleItem()];
            if (!pieces.IsEmpty && File.Exists(OutputPath))
            {
                Log.LogMessage(MessageImportance.High,
                    $"NetWasm code splitting: main module {new FileInfo(OutputPath).Length} bytes ({Path.GetFileName(OutputPath)}).");
            }
            foreach (var piece in pieces) LogPieceSize(piece);
            return true;
        }
        catch (CompilerException exception)
        {
            Log.LogError(exception.Diagnostic.ToString());
            return false;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK026: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }

    private TaskItem CreateModuleItem()
    {
        var item = LiteralItem.Of(Path.GetFullPath(OutputPath));
        item.SetText("Kind", "RawModule");
        item.SetText("MediaType", "application/wasm");
        item.SetText("WasmTarget", Target);
        item.SetText("WasiVersion", "0.2");
        return item;
    }

    // Code splitting (docs/code-splitting.md): each piece the link wrote beside OutputPath, as <output>.<piece>.lazy.wasm.
    // NetWasmReadLazyPiecesTask hands the pieces to the deployment, also when a build skips the link.
    private void LogPieceSize(LazyPiece piece)
    {
        if (!File.Exists(piece.OutputPath)) return;
        Log.LogMessage(MessageImportance.High,
            $"NetWasm code splitting: piece '{piece.Name}' {new FileInfo(piece.OutputPath).Length} bytes " +
            $"({Path.GetFileName(piece.OutputPath)})" + (piece.KeptFunctions == 0 ? "." :
                $"; {piece.KeptFunctions} of its functions stay in the main module because they cannot move (the " +
                "compiler's debug log names each and why)."));
    }

    private FinalWasmOptimization ParseOptimization() =>
        FinalWasmOptimizationParser.Parse(Optimization);

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
