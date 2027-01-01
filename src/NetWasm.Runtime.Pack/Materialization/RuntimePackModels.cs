// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using System.Text.Json.Serialization;
using NetWasm.Runtime.Pack.Planning;

namespace NetWasm.Runtime.Pack.Materialization;

internal sealed record RuntimePackManifest(
    int SchemaVersion,
    string RuntimeAbi,
    string EmscriptenVersion,
    long WasmPageSize,
    ImmutableArray<string> Exports,
    RuntimePackProvenance Provenance,
    ImmutableArray<RuntimePackTarget> Targets)
{
    public string DefaultGarbageCollector { get; init; } = string.Empty;
    public ImmutableArray<RuntimeFunctionInlineIntent> InlineIntents { get; init; } = [];
    internal ImmutableDictionary<(string Target, string GarbageCollector), RuntimePackTarget> TargetLookup { get; init; } =
        ImmutableDictionary<(string Target, string GarbageCollector), RuntimePackTarget>.Empty;
}

internal sealed record RuntimeFunctionInlineIntent(
    string Export,
    RuntimeFunctionInlinePreference Preference);

[JsonConverter(typeof(JsonStringEnumConverter<RuntimeFunctionInlinePreference>))]
internal enum RuntimeFunctionInlinePreference
{
    Never,
    Aggressive,
}

internal sealed record RuntimePackProvenance(
    string BuildSeam,
    string Configuration,
    string ToolchainFile,
    string ToolchainFingerprint,
    string RuntimeSource,
    string LayoutAuthority);

internal sealed record RuntimePackTarget(
    string Target,
    int PointerSizeBytes,
    long Alignment,
    long RuntimeFootprintBytes,
    long NativeStackSizeBytes,
    long DefaultInitialHeapSizeBytes,
    long DefaultMaximumMemorySizeBytes,
    long MaximumMemorySizeBytes,
    RuntimePackAsset RuntimeArchive,
    RuntimePackAsset CollectorArchive,
    RuntimePackAsset AllowedUndefinedSymbols,
    RuntimePackSystemLibraries SystemLibraries)
{
    public string GarbageCollector { get; init; } = string.Empty;
    public RuntimeNativeValidationProfile? NativeValidation { get; init; }
    public RuntimePackSpeedAssets? Speed { get; init; }
    public RuntimePackPlatformArchives? PlatformArchives { get; init; }
    public RuntimePackEmscriptenArchives? EmscriptenArchives { get; init; }
    // The C++ libraries with Wasm exception handling, for archives that throw or catch C++ exceptions.
    public RuntimePackSystemLibraries? ExceptionSystemLibraries { get; init; }
}

// Support for native archives Emscripten built, both linked lazily after the program's own archives: Wasm
// setjmp/longjmp for every output, and stand-ins for Emscripten's JavaScript functions for components, which have no
// JavaScript.
internal sealed record RuntimePackEmscriptenArchives(
    RuntimePackAsset Support,
    RuntimePackAsset StandIns);

// The runtime's WASI uses, and their replacements for a plain core module without WASI; a link
// takes exactly one of the two.
internal sealed record RuntimePackPlatformArchives(
    RuntimePackAsset Wasi,
    RuntimePackAsset NoWasi);

internal sealed record RuntimePackSystemLibraries(
    ImmutableArray<string> Names,
    ImmutableArray<RuntimePackAsset> Assets);

internal sealed record RuntimePackAsset(
    string Path,
    string Sha256);

internal sealed record RuntimeLayout(
    int SchemaVersion,
    string Target,
    long ApplicationStaticDataEnd)
{
    // The optional runtime capabilities the program uses; empty selects the base runtime.
    public ImmutableArray<string> RuntimeFeatures { get; init; } = [];
    public ImmutableArray<RuntimeNativeImport> NativeImports { get; init; } = [];
    // Modules the host supplies; a linked native archive may import from them.
    public ImmutableArray<string> ImportModules { get; init; } = [];
    public RuntimeNativeCallbackSupport? NativeCallbackSupport { get; init; }
}

internal sealed record RuntimeNativeCallbackDescriptor(
    string NativeSymbol,
    string RuntimeImportSymbol,
    string ApplicationExportName,
    string? RuntimeGetterExportName,
    ImmutableArray<RuntimeNativeValueType> Parameters,
    RuntimeNativeValueType? ReturnType);

// The object's unmanaged calli trampolines (Trampolines) follow its callback getters among the
// temporary runtime exports. Native code's indirect calls with the signature of an asking one are sent through it.
internal sealed record RuntimeNativeCallbackSupport(
    string FileName,
    string Sha256,
    ImmutableArray<RuntimeNativeCallbackDescriptor> Callbacks,
    ImmutableArray<string> TemporaryApplicationExports,
    ImmutableArray<string> TemporaryRuntimeExports,
    ImmutableArray<string> Trampolines,
    ImmutableArray<string> AskingTrampolines);

internal sealed record RuntimeMemoryLayoutRequest(
    RuntimePackTarget Target,
    long WasmPageSize,
    long ApplicationStaticDataEnd,
    long? InitialHeapSizeBytes,
    long? MaximumMemorySizeBytes)
{
    // What the runtime's data is aligned to above the application's, when coarser than the
    // target's alignment (0): a dev build rounds it up so that an application whose static data
    // grows a little keeps its linked runtime.
    public long GlobalBaseAlignmentBytes { get; init; }
}

internal sealed record RuntimeMemoryLayout(
    long RuntimeGlobalBase,
    long HeapBase,
    long InitialMemorySizeBytes,
    long MaximumMemorySizeBytes);

internal sealed record RuntimeLinkRequest(
    RuntimePackManifest Manifest,
    RuntimePackTarget Target,
    RuntimeLinkMemoryLimits Layout,
    string AssetRoot,
    ImmutableArray<string> SystemLibraryPaths,
    string OutputPath)
{
    public ImmutableArray<string> RuntimeFeatures { get; init; } = [];
    public ImmutableArray<RuntimeNativeBinding> NativeBindings { get; init; } = [];
    // Entry points of the C library functions the program imports, which the runtime exports for it.
    public ImmutableArray<string> SystemExports { get; init; } = [];
    public string? NativeCallbackObjectPath { get; init; }
    public string? NativeCallbackAllowedUndefinedPath { get; init; }
    // The runtime's undefined functions plus the project's declared env functions, without callbacks.
    public string? AllowedUndefinedPath { get; init; }
    public RuntimeNativeCallbackSupport? NativeCallbackSupport { get; init; }
    // Link the platform functions without WASI, for a plain core module.
    public bool PlainCoreModule { get; init; }
    // A raw WebAssembly output (JsModule, or NetWasmRawWasm) whose JavaScript supplies one of Emscripten's GL
    // functions supplies them all, so it links no stand-ins; every other output links them, as a component does.
    public bool ScriptSuppliesEmscriptenFunctions { get; init; }
}

internal sealed record RuntimeOptimizationRequest(
    RuntimePackTarget Target,
    string OutputPath,
    RuntimeWasmOptimization Optimization)
{
    public long RuntimeGlobalBase { get; init; }
}

internal sealed record RuntimeCommand(
    string ExecutablePath,
    ImmutableArray<string> Arguments,
    string LogPath)
{
    // The most threads a Binaryen tool runs on; null for one per core. Its output does not depend on them.
    public int? MaximumThreads { get; init; }
}

internal sealed record RuntimeBuildIdentity(
    string SdkVersion,
    string CompilerVersion,
    string RuntimeVersion,
    string RuntimePackVersion,
    string HostToolsPackageId,
    string HostToolsPackageVersion,
    string WasmLdVersion,
    string WasmOptVersion,
    string WasmToolsVersion,
    string NodeVersion)
{
    // Tells apart tools that report the same versions (IRuntimeToolStampReader); a cache other projects share would
    // otherwise keep one build of them after another replaced it.
    public string? ToolStamps { get; init; }
}

internal sealed record RuntimeMaterializationRequest(
    string ManifestPath,
    string RuntimeLayoutPath,
    string AssetRoot,
    string WasmLdPath,
    string WasmOptPath,
    string WasmToolsNodePath,
    string WasmToolsCommandPath,
    string WasmToolsModulePath,
    string OutputPath,
    string LogDirectory,
    string CacheDirectory,
    string Target,
    RuntimeWasmOptimization Optimization,
    long? InitialHeapSizeBytes,
    long? MaximumMemorySizeBytes,
    RuntimeBuildIdentity BuildIdentity)
{
    public string? GarbageCollector { get; init; }
    public ImmutableArray<RuntimeNativeLibraryDescriptor> NativeLibraries { get; init; } = [];
    public string? NativeCallbackObjectPath { get; init; }
    // A native wasm-tools of the same release, which validates in place of the WASI one.
    public string? NativeWasmToolsPath { get; init; }
    // A plain core module's runtime: its platform functions use no WASI.
    public bool PlainCoreModule { get; init; }
    // Raw WebAssembly output (JsModule, or NetWasmRawWasm), whose JavaScript host supplies its imports.
    public bool RawWasmOutput { get; init; }
    // Whether NetWasm's JavaScript host runs the output. A plain core module is its embedder's to run.
    public bool RunsOnJavaScriptHost => RawWasmOutput && !PlainCoreModule;
    // The Emscripten JavaScript functions raw output's JavaScript supplies (<NetWasmEnvImport>).
    public ImmutableArray<RuntimeEnvImport> EnvImports { get; init; } = [];
    // <NetWasmRuntimeGlobalBaseAlignment>: see RuntimeMemoryLayoutRequest.
    public long GlobalBaseAlignmentBytes { get; init; }
    // The most threads wasm-opt runs on (<NetWasmMaxCpuCount>). The module is the same, so no cache key holds it.
    public int? MaximumThreads { get; init; }
}

internal sealed record RuntimeMaterializationCacheKeyRequest(
    RuntimeBuildIdentity BuildIdentity,
    RuntimePackManifest Manifest,
    RuntimePackTarget Target,
    RuntimeMemoryLayout Layout,
    RuntimeWasmOptimization Optimization,
    ImmutableArray<string> LinkArguments,
    ImmutableArray<string> OptimizationArguments,
    string AssetRoot,
    string OutputPath);

internal sealed record RuntimeMaterializationCacheKey(string Value)
{
    public string Prefix => Value[..12];
}

internal sealed record RuntimeMaterializationCacheSlot(
    string Target,
    RuntimeWasmOptimization Optimization);

internal enum RuntimeMaterializationCacheOutcome
{
    Miss,
    Hit,
    Corrupt,
}

internal sealed record RuntimeMaterializationCacheRead(
    RuntimeMaterializationCacheOutcome Outcome,
    byte[]? Bytes,
    string? Sha256)
{
    public RuntimeNativeCacheEvidence? NativeEvidence { get; init; }
}

internal sealed record RuntimeNativeMaterializationCacheKeyRequest(
    RuntimeBuildIdentity BuildIdentity,
    RuntimePackManifest Manifest,
    RuntimePackTarget Target,
    RuntimeMemoryPlan Plan,
    ImmutableArray<RuntimeNativeBinding> Bindings,
    RuntimeWasmOptimization Optimization,
    ImmutableArray<string> LinkArguments,
    ImmutableArray<string> OptimizationArguments,
    string AssetRoot,
    string OutputPath)
{
    public RuntimeNativeCallbackSupport? NativeCallbackSupport { get; init; }
    public string? NativeCallbackObjectPath { get; init; }
    public string? NativeCallbackAllowedUndefinedPath { get; init; }
    public ImmutableArray<RuntimeEnvImport> EnvImports { get; init; } = [];
}

internal sealed record RuntimeMaterializationCacheMetrics(
    string Stage,
    string KeyPrefix,
    RuntimeMaterializationCacheOutcome Outcome,
    bool Recomputed,
    long Bytes,
    double LookupMilliseconds,
    double TotalMilliseconds);

internal sealed record RuntimeMaterialization(
    string Target,
    string OutputPath,
    string Sha256,
    string RuntimeAbi,
    string BuildSeam,
    string ToolchainFingerprint,
    long RuntimeGlobalBase,
    long HeapBase,
    long InitialMemorySizeBytes,
    long MaximumMemorySizeBytes,
    RuntimeMaterializationCacheMetrics CacheMetrics)
{
    public string GarbageCollector { get; init; } = string.Empty;
    public ImmutableArray<RuntimeLinkExport> InternalRuntimeExports { get; init; } = [];
    public ImmutableArray<RuntimeLinkExport> InternalApplicationExports { get; init; } = [];
}
