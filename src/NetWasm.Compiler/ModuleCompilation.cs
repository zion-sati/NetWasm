// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel.HotReload;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Pipeline.Warnings;
using NetWasm.Compiler.StackTraces;
using NetWasm.Compiler.Symbols;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission;

namespace NetWasm.Compiler;

/// <summary>
/// A compile's module and what a host writes beside it, without the analyzed program and
/// layouts: what a build needs, which a compile the early cutoff serves from the last one
/// can give too.
/// </summary>
public sealed record ModuleCompilationResult(
    byte[] ApplicationModule,
    HostInteropManifest InteropManifest,
    int StaticDataEnd)
{
    public ImmutableArray<WasmFunctionImport> FunctionImports { get; init; } = [];
    public ImmutableArray<WasmNativeImport> NativeImports { get; init; } = [];
    public ImmutableArray<string> RuntimeFeatures { get; init; } = [];
    public WasmNativeCallbackSupportArtifact? NativeCallbackSupport { get; init; }
    public SymbolSidecarArtifact? TypeSymbols { get; init; }
    public SymbolSidecarArtifact? MethodSymbols { get; init; }

    // The entry point's metadata token in the entry assembly, when the program has one.
    public int? EntryPointToken { get; init; }

    // Whether the entry point runs to completion when called: false for an asynchronous
    // entry the host drives.
    public bool SynchronousEntry { get; init; } = true;

    // Whether the early cutoff served the compile by patching the last compile's module.
    public bool PatchedLastCompile { get; init; }

    // In a hot-reload build, the functions the module calls through its table, by index.
    public ImmutableArray<int> SlottedFunctions { get; init; } = [];

    // In a hot-reload build served from the last compile, the module that gives a program running that compile's module
    // what changed (PatchModuleWriter); null where the program has to start again.
    public byte[]? Patch { get; init; }

    // In a hot-reload build, what a program that starts from the whole module there is (CompilerOptions.HotReloadBase) needs to be
    // this one; null where this module is needed whole. The application module then calls no function through its table, which
    // only a module that runs needs.
    public HotReloadLoadPatch? LoadPatch { get; init; }

    // In a hot-reload build, why a program running the last compile's module has to start again; null where it takes the
    // patch, and where there is no last compile.
    public string? RestartReason { get; init; }

    // Which hot-reload build the application module is, and which one the patch applies to; null in any other build.
    public HotReloadBuild? HotReloadBuild { get; init; }

    // What the build was told of the program.
    internal ImmutableArray<ProgramWarning> Warnings { get; init; } = [];

    internal PatchLedger? PatchLedger { get; init; }

    internal PatchContent? PatchContent { get; init; }

    // Which hot-reload build an edit the early cutoff served made; null where the module's own digest says it.
    internal string? HotReloadId { get; init; }

    internal BaseModuleChanges? BaseChanges { get; init; }

    // The lazily loaded pieces code splitting cut from the application module, by number
    // (docs/code-splitting.md); empty without code splitting.
    public ImmutableArray<CodeSplittingPiece> Pieces { get; init; } = [];

    public static ModuleCompilationResult Of(CompilationResult result)
    {
        ArgumentNullException.ThrowIfNull(result);
        var entry = result.Program.EntryPoint;
        return new(result.ApplicationModule, result.InteropManifest, result.StaticDataEnd)
        {
            FunctionImports = result.FunctionImports,
            NativeImports = result.NativeImports,
            RuntimeFeatures = result.RuntimeFeatures,
            NativeCallbackSupport = result.NativeCallbackSupport,
            TypeSymbols = result.TypeSymbols,
            MethodSymbols = result.MethodSymbols,
            Pieces = result.Pieces,
            SlottedFunctions = result.SlottedFunctions,
            PatchLedger = result.PatchLedger,
            PatchContent = result.PatchContent,
            BaseChanges = result.BaseChanges,
            EntryPointToken = entry?.Key.MetadataToken,
            // An asynchronous Main is a callback-lifted wasi:cli/run.
            SynchronousEntry = entry is null ||
                !result.Program.JavaScriptAsyncBindings.ContainsKey(entry.Key),
        };
    }
}

/// <summary>
/// Compiles a module for a build. With compiled units on, when only method bodies changed
/// and each edited method adds to the program what it added last time, the last compile's
/// module is patched with the edited methods instead of compiling the program again.
/// </summary>
public interface INetWasmModuleCompiler
{
    ModuleCompilationResult Compile(CompilerOptions options);
}

internal sealed class NetWasmModuleCompilationPipeline(
    ICompilationPipelineExecutor executor,
    NetWasm.Extensions.Logging.ILogger<CompilerDiagnosticCompilationDecorator> logger,
    ICompilerDiagnosticLogPathResolver logPaths,
    ICompilerMemoryWatch memory) : INetWasmModuleCompiler
{
    public ModuleCompilationResult Compile(CompilerOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        return CompilerDiagnosticCompilationDecorator.Logged(logger, logPaths, options, () =>
        {
            using var watch = memory.Watch();
            return executor.Execute(options, serveFromLastCompile: true).Module;
        });
    }
}

/// <summary>A compile's result in full when it ran in full, and its module in any case.</summary>
internal sealed record CompilationOutcome(CompilationResult? Full, ModuleCompilationResult Module);
