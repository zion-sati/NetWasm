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

namespace NetWasm.Compiler.Tasks.MsBuild;

public sealed class NetWasmLinkRawModuleTask : Microsoft.Build.Utilities.Task
{
    private readonly IRawModuleLinkSessionFactory _sessions;
    private readonly IInternalRuntimeExportReader _exports;
    private readonly IManagedInliningHintsParser _inlineHints;

    public NetWasmLinkRawModuleTask()
        : this(CompilerTaskComposition.CreateRawModuleLinkSessionFactory(), CompilerTaskComposition.CreateInternalRuntimeExportReader(),
            new ManagedInliningHintsParser())
    {
    }

    internal NetWasmLinkRawModuleTask(IRawModuleLinkSessionFactory sessions, IInternalRuntimeExportReader exports,
        IManagedInliningHintsParser inlineHints)
    {
        _sessions = sessions ?? throw new ArgumentNullException(nameof(sessions));
        _exports = exports ?? throw new ArgumentNullException(nameof(exports));
        _inlineHints = inlineHints ?? throw new ArgumentNullException(nameof(inlineHints));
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

    public string NativeBinaryenWasmOptPath { get; set; } = string.Empty;


    [Required]
    public string Target { get; set; } = string.Empty;

    public string Optimization { get; set; } = "Oz";
    public string ManagedInliningHints { get; set; } = "Auto";

    // Repeats wasm-opt's preset until the module stops shrinking.
    public bool OptimizerConverge { get; set; }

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

    [Output]
    public ITaskItem[] Modules { get; private set; } = [];

    // Code splitting (docs/code-splitting.md): the lazily loaded pieces written beside OutputPath, as
    // <output>.<piece>.lazy.wasm, from the list nwc writes beside the core module.
    [Output]
    public ITaskItem[] LazyPieces { get; private set; } = [];

    public override bool Execute()
    {
        Modules = [];
        LazyPieces = [];
        try
        {
            var componentTarget = Target switch
            {
                "wasm32" => ComponentTarget.Wasm32Wasi02,
                "wasm64" => ComponentTarget.Wasm64Wasi02,
                _ => throw new InvalidOperationException(
                    "The NetWasm raw-module target must be wasm32 or wasm64."),
            };
            var optimization = ParseOptimization();
            var optimizationOverrides = OptimizerOverridesParser.Apply(
                _inlineHints.Parse(ManagedInliningHints), OptimizerConverge, OptimizerLowMemoryUnused);
            var internalExports = _exports.Read(InternalRuntimeExports);
            var internalApplicationExports = _exports.Read(
                InternalApplicationExports);
            var pieces = LazyPieceList.Read(CoreModulePath, OutputPath);
            LazyPieceList.DeleteStale(OutputPath, pieces);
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
                    NullIfEmpty(NativeBinaryenWasmOptPath)),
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
                Pieces = [.. pieces.Select(piece => new RawModuleLinkPiece(piece.ModulePath, piece.OutputPath))],
            });
            Modules = [CreateModuleItem()];
            if (!pieces.IsEmpty && File.Exists(OutputPath))
            {
                Log.LogMessage(MessageImportance.High,
                    $"NetWasm code splitting: main module {new FileInfo(OutputPath).Length} bytes ({Path.GetFileName(OutputPath)}).");
            }
            LazyPieces = [.. pieces.Select(CreatePieceItem)];
            return true;
        }
        catch (CompilerException exception)
        {
            Log.LogError(exception.Diagnostic.ToString());
            return false;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWSDK026: {exception.Message}");
            return false;
        }
    }

    private TaskItem CreateModuleItem()
    {
        var item = new TaskItem(Path.GetFullPath(OutputPath));
        item.SetMetadata("Kind", "RawModule");
        item.SetMetadata("MediaType", "application/wasm");
        item.SetMetadata("WasmTarget", Target);
        item.SetMetadata("WasiVersion", "0.2");
        return item;
    }

    private TaskItem CreatePieceItem(LazyPieceList.Piece piece)
    {
        var item = new TaskItem(Path.GetFullPath(piece.OutputPath));
        item.SetMetadata("Kind", "LazyPiece");
        item.SetMetadata("PieceName", piece.Name);
        item.SetMetadata("PieceNumber", piece.Number.ToString(System.Globalization.CultureInfo.InvariantCulture));
        item.SetMetadata("MediaType", "application/wasm");
        item.SetMetadata("WasmTarget", Target);
        if (File.Exists(piece.OutputPath))
        {
            Log.LogMessage(MessageImportance.High,
                $"NetWasm code splitting: piece '{piece.Name}' {new FileInfo(piece.OutputPath).Length} bytes " +
                $"({Path.GetFileName(piece.OutputPath)}).");
        }
        return item;
    }

    private FinalWasmOptimization ParseOptimization() =>
        FinalWasmOptimizationParser.Parse(Optimization);

    private static string? NullIfEmpty(string value) =>
        string.IsNullOrWhiteSpace(value) ? null : value;
}
