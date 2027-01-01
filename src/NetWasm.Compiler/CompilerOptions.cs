// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata.CallReplacements;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm;
using NetWasm.Compiler.Wasm.Emission;
using NetWasm.Compiler.Diagnostics;
using NetWasm.Extensions.Logging;

namespace NetWasm.Compiler;

public enum CompilerEntryPointKind
{
    RawFunction,
    ManagedExecutable,
    Library,
}

public sealed record RequestedExport(string Name, string TypeName, string MethodName);

public sealed record CompilerOptions(
    string EntryAssemblyPath,
    ImmutableArray<string> ReferencePaths,
    string EntryTypeName,
    string EntryMethodName,
    ImmutableArray<RequestedExport> Exports,
    WasmTarget Target = WasmTarget.Wasm32,
    string? DiagnosticTracePath = null,
    string? DiagnosticLogPath = null,
    string? WitPath = null,
    string? WitWorld = null,
    ImmutableArray<string> SourcePaths = default,
    ImmutableDictionary<string, string>? ReferenceAssemblyAliases = null,
    bool EmitTypeNames = false,
    bool EmitStackTrace = false,
    int? EntryMethodToken = null,
    CompilerEntryPointKind EntryPointKind = CompilerEntryPointKind.RawFunction,
    ICompilerMetricsObserver? MetricsObserver = null,
    string? IntermediateOutputPath = null,
    bool UseJavaScriptExportBoundary = false,
    string? ProjectDirectory = null,
    string? PathMap = null,
    bool StructuredDiagnostics = false,
    FinalWasmOptimization Optimization = FinalWasmOptimization.Oz,
    WasmOptimizationOverrides? OptimizationOverrides = null,
    ImmutableArray<string> MetadataReferencePaths = default)
{
    /// <summary>
    /// Where the entry assembly is read from, for one that is not in its place yet; null where it is. Its name and all that
    /// is kept of the compile go by <see cref="EntryAssemblyPath"/>.
    /// </summary>
    public string? EntryAssemblyImagePath { get; init; }

    /// <summary>Original declaration images used for contract validation, never executable references.</summary>
    public ImmutableArray<string> OriginalContractReferencePaths { get; init; } = [];

    public ImmutableArray<CompilationReferenceOrigin> ReferenceOrigins { get; init; } = [];

    // The JavaScript host answers every call about a file at once, so CoreLib leaves out the code that waits for a later
    // answer. A module whose host may have other files, or is not known, needs that code.
    public bool HostFilesAnswerAtOnce { get; init; }

    // The JavaScript host is one that NetWasm writes, and the app serves neither standard output nor standard error, so
    // CoreLib hands the host what it writes with one call instead of a WASI stream. Another host may not have that call.
    public bool HostTakesOutput { get; init; }

    // The JavaScript host is one that NetWasm writes, so CoreLib takes the program's names of its types and methods from it
    // with one call instead of opening their files. Another host may not have that call.
    public bool HostGivesSymbols { get; init; }

    // The collector the program runs with, which decides what its code does around a store of a reference.
    // None is the runtime's default collector, which asks nothing of compiled code.
    public RuntimeCollector? Collector { get; init; }
    // Keep and reuse compiled units under IntermediateOutputPath. nwc and the SDK turn them
    // on by default at O0; at an optimizing level they are reused only when asked for.
    public bool CompiledUnits { get; init; }

    // Emit every method a unit restores as well, and fail the compile when the two bodies
    // differ: proves units sound on a workload (tests, diagnosis). Costs a full emission.
    public bool VerifyCompiledUnits { get; init; }

    // At None and O0, analyze the program at O1 as well, and fail the compile when the two reach different host
    // imports, naming each one with how it was reached: an optimization level never changes which imports a program
    // has. Costs one more analysis (tests, the dev-loop levels lane).
    public bool VerifyImportParity { get; init; }

    // Select every dispatch site's targets afresh in each reduction round as well, and fail the compile when a
    // selection carried over from the last round differs: proves the reuse sound on a workload (tests, diagnosis).
    // Costs the selections the reuse saves.
    public bool VerifyRoundReuse { get; init; }

    // Shuffle each batch of the reachability closure's work (queued methods, intrinsic address bodies, dispatches) by
    // this seed instead of taking it as queued: shows what depends on the order work arrives in (tests).
    public int? ClosureOrderSeed { get; init; }

    // Modules the project's native archives import from; the host supplies
    // them beside the modules [WasmImportLinkage] imports name.
    public ImmutableArray<string> ImportModules { get; init; } = [];

    // The native libraries the program links, by NetWasmLibraryName. When given, a P/Invoke into any other library
    // compiles to a body that throws DllNotFoundException (NativeLibraryBinding); when null, every P/Invoke binds.
    public ImmutableArray<string>? LinkedNativeLibraries { get; init; }

    // A reached method whose IL names a member its declaring type lacks fails the compile (NW1016). Otherwise it
    // compiles to a body that throws MissingMethodException or MissingFieldException when called, as .NET throws
    // when it first compiles such a method, and the compile warns NW1016 for it.
    public bool MissingApiAsError { get; init; }

    // A program no JavaScript host runs fails the compile if it reaches JavaScript interop (NW1023), naming every such
    // method. Otherwise each throws PlatformNotSupportedException when called, as .NET's does off the browser, and the
    // compile warns NW1023 for it.
    public bool JavaScriptInteropAsError { get; init; }

    // A program without exceptions: a check that fails traps, and code that throws or handles an exception fails the
    // compile (NW1028), naming every site. Its behavior differs from .NET's, so no optimization level turns it on.
    public bool Barebones { get; init; }

    // Qualification: dispatch sites whose receivers the receiver flow analysis follows precisely check each receiver
    // against its set and fail fast outside it (RECEIVER_TYPE_FLOW_DESIGN.md, step B). Dispatch is unchanged.
    public bool ReceiverFlowAudit { get; init; }

    // Qualification: code that no value the value set analysis found lets run stays and fails fast where it starts
    // (VALUE_SET_REACHABILITY_DESIGN.md, 5.3). O0, which follows no values, checks nothing.
    public bool ValueSetAudit { get; init; }

    // The least severe entries the diagnostic log keeps. Trace, the most detailed (an entry for each emitted
    // function and each method's metrics), is left out unless asked for: it is nearly all of a large program's log.
    public LogLevel DiagnosticLogLevel { get; init; } = LogLevel.Debug;

    // The native archives the program links, each with its library's NetWasmLibraryName. A C variadic function that
    // P/Invokes declare through fixed-signature overloads takes the type its archive gives it.
    public ImmutableArray<(string Library, string Path)> NativeArchives { get; init; } = [];

    // The project's feature switches the compiler folds: Trim="true" RuntimeHostConfigurationOption items with a
    // Boolean value. A call to a [FeatureSwitchDefinition] getter of one becomes its value.
    public ImmutableDictionary<string, bool> FeatureSwitches { get; init; } = ImmutableDictionary<string, bool>.Empty;

    // The project's RuntimeHostConfigurationOption items, in name order: AppContext reads them as .NET reads
    // runtimeconfig.json's properties.
    public ImmutableArray<(string Name, string Value)> RuntimeProperties { get; init; } = [];

    // Calls of the program that call another method instead of the one they name, as a build step before this compile
    // chose them. Each must fit the program exactly, or the compile fails (NW1027).
    public ImmutableArray<CallReplacement> CallReplacements { get; init; } = [];

    // Code splitting (NetWasmCodeSplitting): the code only a NetWasm.Splitting.LazyModule.LoadAsync body reaches moves
    // into a lazily loaded piece of its own (docs/code-splitting.md). The closed world, its layouts and type numbering
    // are the whole program's; only where functions live changes. Off, the module is what it was without the option.
    public bool CodeSplitting { get; init; }

    // Hot reload: the assemblies, by name, whose methods a patch may replace in the running program, the solution's own
    // projects. The module calls them through a table, takes no type for the last one there will be and sets aside room
    // for a patch's data, types and statics. Only at O0. Empty, the module is what it was without
    // the option.
    public ImmutableArray<string> HotReloadAssemblies { get; init; } = [];

    /// <summary>
    /// The ID of the hot-reload build whose whole module the build before this one left, and may stay for a program that starts to
    /// apply a load patch to (<see cref="ModuleCompilationResult.LoadPatch"/>); null where this build's module is needed whole.
    /// </summary>
    public string? HotReloadBase { get; init; }

    // A plain core module (a Library build of a WIT world): it imports only the world's
    // functions, with no WASI and no Component Model event loop, for engines without the
    // Component Model. Its platform services are the program's bindings or throw.
    public bool PlainCoreModule { get; init; }

    // Methods nothing is inlined into: the compile is repeated with those whose functions came out over an
    // engine limit (FunctionLimitRecompilingExecutor), so it starts empty.
    internal ImmutableHashSet<EntityKey> InliningExcludedMethods { get; init; } = [];

    // The program's deployed file name, <assembly>.wasm as the SDK names it, which its sidecars' names
    // extend (App.wasm.type-symbols) and under which the program opens them.
    public string ProgramFileName =>
        System.IO.Path.GetFileNameWithoutExtension(EntryAssemblyPath) + ".wasm";
}

public sealed partial record CompilationResult(
    byte[] ApplicationModule,
    ReachableProgram Program,
    ManagedLayoutSnapshot Layouts,
    HostInteropManifest InteropManifest,
    int StaticDataEnd)
{
    public ImmutableArray<WasmFunctionImport> FunctionImports { get; init; } = [];
    public ImmutableArray<WasmNativeImport> NativeImports { get; init; } = [];
    public ImmutableArray<string> RuntimeFeatures { get; init; } = [];
    public WasmNativeCallbackSupportArtifact? NativeCallbackSupport { get; init; }

    // In a hot-reload build, the functions its module calls through its table, by index.
    public ImmutableArray<int> SlottedFunctions { get; init; } = [];

    // The room a hot-reload build leaves for what its edits add.
    internal PatchLedger? PatchLedger { get; init; }

    // What a program running the last compile's module takes of this one; none where it has to start again.
    internal PatchContent? PatchContent { get; init; }

    internal BaseModuleChanges? BaseChanges { get; init; }

    // With code splitting, the lazily loaded pieces cut from the module, in name order; ApplicationModule is then the
    // main module. Empty otherwise.
    public ImmutableArray<CodeSplittingPiece> Pieces { get; init; } = [];
}

/// <summary>
/// A lazily loaded piece: its name, its module, the number of functions it took from the main module, and the number
/// the host knows it by (its position in name order).
/// </summary>
public sealed record CodeSplittingPiece(string Name, int Number, byte[] Module, int FunctionCount)
{
    /// <summary>The methods the piece took, by name, in order: what a build reports a piece holds.</summary>
    public ImmutableArray<string> Methods { get; init; } = [];

    /// <summary>
    /// How many functions of the piece's methods stayed in the main module because they cannot move: they use a
    /// table, take a function reference or use a segment. The compiler's debug log names each and why.
    /// </summary>
    public int KeptFunctionCount { get; init; }
}
