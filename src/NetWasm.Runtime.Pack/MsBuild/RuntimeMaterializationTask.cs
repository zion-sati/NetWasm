// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Hosting.Build.MsBuild;
using NetWasm.Runtime.Pack.Composition;
using NetWasm.Runtime.Pack.Materialization;
using NetWasm.Runtime.Pack.Planning;

namespace NetWasm.Runtime.Pack.MsBuild;

public sealed class RuntimeMaterializationTask : Task
{
    // Makes the materializer for a shared cache's directory, or for none.
    private readonly Func<string?, IRuntimeModuleMaterializer> _materializers;
    private readonly INativeLibraryItemReader _nativeLibraries;
    private readonly IRuntimeToolStampReader _toolStamps;

    public RuntimeMaterializationTask()
        : this(
            RuntimeMaterializationComposition.Create,
            RuntimeMaterializationComposition.CreateNativeLibraryItemReader(),
            RuntimeMaterializationComposition.CreateToolStampReader())
    {
    }

    internal RuntimeMaterializationTask(
        Func<string?, IRuntimeModuleMaterializer> materializers,
        INativeLibraryItemReader nativeLibraries,
        IRuntimeToolStampReader toolStamps)
    {
        _materializers = materializers ?? throw new ArgumentNullException(nameof(materializers));
        _nativeLibraries = nativeLibraries ?? throw new ArgumentNullException(nameof(nativeLibraries));
        _toolStamps = toolStamps ?? throw new ArgumentNullException(nameof(toolStamps));
    }

    [Required]
    public string ManifestPath { get; set; } = string.Empty;

    [Required]
    public string RuntimeLayoutPath { get; set; } = string.Empty;

    [Required]
    public string AssetRoot { get; set; } = string.Empty;

    [Required]
    public string WasmLdPath { get; set; } = string.Empty;

    public string WasmOptPath { get; set; } = string.Empty;

    [Required]
    public string WasmToolsNodePath { get; set; } = string.Empty;

    [Required]
    public string WasmToolsCommandPath { get; set; } = string.Empty;

    [Required]
    public string WasmToolsModulePath { get; set; } = string.Empty;

    // The host tools' native wasm-tools of the same release, run in place of the WASI one.
    public string NativeWasmToolsPath { get; set; } = string.Empty;

    [Required]
    public string OutputPath { get; set; } = string.Empty;

    [Required]
    public string LogDirectory { get; set; } = string.Empty;

    [Required]
    public string CacheDirectory { get; set; } = string.Empty;

    // The folder for the runtimes that projects share (NetWasmRuntimeSharedCacheDirectory): empty for the user's local
    // application data, "none" to share no runtime.
    public string SharedCacheDirectory { get; set; } = string.Empty;

    // Where a relative SharedCacheDirectory starts, whatever directory the build engine runs in.
    [Required]
    public string ProjectDirectory { get; set; } = string.Empty;

    [Required]
    public string Target { get; set; } = string.Empty;

    public string Optimization { get; set; } = "Oz";

    public string GarbageCollector { get; set; } = string.Empty;

    public string InitialHeapSizeBytes { get; set; } = string.Empty;

    public string GlobalBaseAlignmentBytes { get; set; } = string.Empty;

    public string MaximumMemorySizeBytes { get; set; } = string.Empty;

    // The most threads wasm-opt runs on (NetWasmMaxCpuCount); empty for one per core.
    public string MaxCpuCount { get; set; } = string.Empty;

    public ITaskItem[] NativeLibraries { get; set; } = [];

    public string NativeCallbackObjectPath { get; set; } = string.Empty;

    // A plain core module's runtime, whose platform functions use no WASI.
    public bool PlainCoreModule { get; set; }

    // Raw WebAssembly output (JsModule, or NetWasmRawWasm), whose JavaScript host supplies its imports.
    public bool RawWasmOutput { get; set; }

    // <NetWasmEnvImport> items: Emscripten JavaScript functions (Include) raw output's JavaScript supplies through an
    // import module of the project's (Module).
    public ITaskItem[] EnvImports { get; set; } = [];

    [Required]
    public string SdkVersion { get; set; } = string.Empty;

    [Required]
    public string CompilerVersion { get; set; } = string.Empty;

    [Required]
    public string RuntimeVersion { get; set; } = string.Empty;

    [Required]
    public string RuntimePackVersion { get; set; } = string.Empty;

    [Required]
    public string HostToolsPackageId { get; set; } = string.Empty;

    [Required]
    public string HostToolsPackageVersion { get; set; } = string.Empty;

    [Required]
    public string WasmLdVersion { get; set; } = string.Empty;

    [Required]
    public string WasmOptVersion { get; set; } = string.Empty;

    [Required]
    public string WasmToolsVersion { get; set; } = string.Empty;

    [Required]
    public string NodeVersion { get; set; } = string.Empty;

    [Output]
    public ITaskItem[] RuntimeModules { get; private set; } = [];

    public override bool Execute()
    {
        RuntimeModules = [];
        try
        {
            var garbageCollector = GarbageCollector.Length == 0 ? null : GarbageCollector;
            if (garbageCollector is not null && !RuntimeGarbageCollectors.IsSupported(garbageCollector))
                throw new InvalidTaskInputException(RuntimeGarbageCollectors.ValidationMessage);
            var materializer = _materializers(RuntimeMaterializationSharedCachePaths.Resolve(SharedCacheDirectory, ProjectDirectory));
            var materialization = materializer.Materialize(new(
                ManifestPath,
                RuntimeLayoutPath,
                AssetRoot,
                WasmLdPath,
                WasmOptPath,
                WasmToolsNodePath,
                WasmToolsCommandPath,
                WasmToolsModulePath,
                OutputPath,
                LogDirectory,
                CacheDirectory,
                Target,
                ParseOptimization(Optimization),
                ParseOptionalSize(InitialHeapSizeBytes),
                ParseOptionalSize(MaximumMemorySizeBytes),
                new(
                    SdkVersion,
                    CompilerVersion,
                    RuntimeVersion,
                    RuntimePackVersion,
                    HostToolsPackageId,
                    HostToolsPackageVersion,
                    WasmLdVersion,
                    WasmOptVersion,
                    WasmToolsVersion,
                    NodeVersion)
                {
                    ToolStamps = _toolStamps.Read([WasmLdPath, WasmOptPath]),
                })
            {
                GarbageCollector = garbageCollector,
                NativeLibraries = _nativeLibraries.Read(NativeLibraries),
                NativeCallbackObjectPath = NativeCallbackObjectPath,
                NativeWasmToolsPath = NativeWasmToolsPath.Length == 0 ? null : NativeWasmToolsPath,
                PlainCoreModule = PlainCoreModule,
                RawWasmOutput = RawWasmOutput,
                EnvImports = [.. EnvImports.Select(item => new RuntimeEnvImport(item.ItemSpec, item.GetMetadata("Module")))],
                GlobalBaseAlignmentBytes = ParseOptionalSize(GlobalBaseAlignmentBytes) ?? 0,
                MaximumThreads = MaxCpuCountParser.Parse(MaxCpuCount, Environment.ProcessorCount),
            });
            RuntimeModules = [CreateRuntimeModule(materialization)];
            LogCacheMetrics(materialization.CacheMetrics);
            return true;
        }
        catch (Exception exception)
        {
            Log.LogError($"NWPACK001: {TaskFailureText.Describe(exception)}");
            return false;
        }
    }

    private static RuntimeWasmOptimization ParseOptimization(string value) => value switch
    {
        "None" => RuntimeWasmOptimization.None,
        "O0" => RuntimeWasmOptimization.O0,
        "O1" => RuntimeWasmOptimization.O1,
        "O2" => RuntimeWasmOptimization.O2,
        "O3" => RuntimeWasmOptimization.O3,
        "Os" => RuntimeWasmOptimization.Os,
        "Oz" => RuntimeWasmOptimization.Oz,
        _ => throw new InvalidTaskInputException("The NetWasm optimization property is invalid."),
    };

    private static long? ParseOptionalSize(string value)
    {
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (!long.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var size) || size < 0)
        {
            throw new InvalidTaskInputException("A NetWasm memory size property is invalid.");
        }

        return size;
    }

    private static TaskItem CreateRuntimeModule(RuntimeMaterialization materialization)
    {
        var item = LiteralItem.Of(materialization.OutputPath);
        item.SetText("Kind", "RuntimeModule");
        item.SetText("WasmTarget", materialization.Target);
        item.SetText("GarbageCollector", materialization.GarbageCollector);
        item.SetText("RuntimeGlobalBase", Format(materialization.RuntimeGlobalBase));
        item.SetText("HeapBase", Format(materialization.HeapBase));
        item.SetText("InitialMemorySizeBytes", Format(materialization.InitialMemorySizeBytes));
        item.SetText("MaximumMemorySizeBytes", Format(materialization.MaximumMemorySizeBytes));
        item.SetText("Digest", materialization.Sha256);
        item.SetText("RuntimeAbi", materialization.RuntimeAbi);
        item.SetText("BuildSeam", materialization.BuildSeam);
        item.SetText("ToolchainFingerprint", materialization.ToolchainFingerprint);
        ((ITaskItem2)item).SetMetadataValueLiteral("InternalRuntimeExports", JsonSerializer.Serialize(materialization.InternalRuntimeExports, RuntimePackJsonContext.Default.ImmutableArrayRuntimeLinkExport));
        ((ITaskItem2)item).SetMetadataValueLiteral(
            "InternalApplicationExports",
            JsonSerializer.Serialize(materialization.InternalApplicationExports, RuntimePackJsonContext.Default.ImmutableArrayRuntimeLinkExport));
        return item;
    }

    private void LogCacheMetrics(RuntimeMaterializationCacheMetrics metrics) =>
        Log.LogMessage(
            MessageImportance.Low,
            "NetWasm cache: stage={0} key={1} outcome={2} recomputed={3} bytes={4} lookupMs={5:F3} totalMs={6:F3}",
            metrics.Stage,
            metrics.KeyPrefix,
            metrics.Outcome.ToString().ToLowerInvariant(),
            metrics.Recomputed.ToString().ToLowerInvariant(),
            metrics.Bytes,
            metrics.LookupMilliseconds,
            metrics.TotalMilliseconds);

    private static string Format(long value) => value.ToString(CultureInfo.InvariantCulture);
}
