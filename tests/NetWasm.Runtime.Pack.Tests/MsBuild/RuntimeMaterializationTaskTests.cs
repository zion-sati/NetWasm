// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using Microsoft.Build.Framework;
using Microsoft.Build.Utilities;
using NetWasm.Runtime.Pack.Materialization;
using NetWasm.Runtime.Pack.MsBuild;
using NetWasm.Runtime.Pack.Planning;
using NetWasm.Runtime.Pack.Tests.TestSupport;

namespace NetWasm.Runtime.Pack.Tests.MsBuild;

public sealed class RuntimeMaterializationTaskTests
{
    [Theory]
    [InlineData("", null)]
    [InlineData("Compact", "Compact")]
    [InlineData("NetWasm", "NetWasm")]
    [InlineData("NetWasmGen", "NetWasmGen")]
    [InlineData("Bump", "Bump")]
    public void ForwardsOptionalCanonicalCollectorAndResolvedMetadata(string value, string? expected)
    {
        var actor = new RecordingMaterializer(Materialization() with { GarbageCollector = expected ?? "Compact" });
        var task = Create(actor, new RecordingBuildEngine());
        task.GarbageCollector = value;
        Assert.True(task.Execute());
        Assert.Equal(expected, actor.Request!.GarbageCollector);
        Assert.Equal(expected ?? "Compact", Assert.Single(task.RuntimeModules).GetMetadata("GarbageCollector"));
    }

    [Fact]
    public void ForwardsTheCoreLimit()
    {
        var actor = new RecordingMaterializer(Materialization());
        var task = Create(actor, new RecordingBuildEngine());
        task.MaxCpuCount = "1";
        Assert.True(task.Execute());
        Assert.Equal(Environment.ProcessorCount > 1 ? 1 : (int?)null, actor.Request!.MaximumThreads);
    }

    [Fact]
    public void RejectsAnInvalidCoreLimitBeforeMaterialization()
    {
        var actor = new RecordingMaterializer(Materialization());
        var build = new RecordingBuildEngine();
        var task = Create(actor, build);
        task.MaxCpuCount = "0";
        Assert.False(task.Execute());
        Assert.Null(actor.Request);
        Assert.Single(build.Errors);
    }

    [Fact]
    public void ANamedFolderHoldsTheSharedCache()
    {
        using var directory = new TemporaryDirectory();

        Assert.Equal(Path.Combine(directory.Path, "NetWasm", "runtime-cache"), SharedCacheOf(directory.Path));
    }

    // The build engine may run in another folder than the project's.
    [Fact]
    public void ARelativeFolderStartsAtTheProject()
    {
        using var directory = new TemporaryDirectory();
        var project = directory.PathTo("project");

        Assert.Equal(Path.Combine(project, "shared", "NetWasm", "runtime-cache"), SharedCacheOf("shared", project));
        Assert.Equal(directory.PathTo(Path.Combine("shared", "NetWasm", "runtime-cache")),
            SharedCacheOf(Path.Combine("..", "shared"), project));
    }

    [Theory]
    [InlineData("none")]
    [InlineData("None")]
    [InlineData(" none ")]
    public void ABuildCanKeepNoSharedCache(string value) => Assert.Null(SharedCacheOf(value));

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void WithoutASettingTheUsersFolderHoldsTheSharedCache(string value) =>
        Assert.Equal(
            RuntimeMaterializationSharedCachePaths.DirectoryUnder(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)),
            SharedCacheOf(value));

    private static string? SharedCacheOf(string setting, string? project = null)
    {
        var asked = new List<string?>();
        var materializer = new RecordingMaterializer(Materialization());
        var task = Create(
            directory =>
            {
                asked.Add(directory);
                return materializer;
            },
            new RecordingBuildEngine());
        task.SharedCacheDirectory = setting;
        if (project is not null) task.ProjectDirectory = project;

        Assert.True(task.Execute());

        return Assert.Single(asked);
    }

    [Fact]
    public void ForwardsEnvImportsWithTheirModules()
    {
        var actor = new RecordingMaterializer(Materialization());
        var task = Create(actor, new RecordingBuildEngine());
        var item = new TaskItem("glClear");
        item.SetMetadata("Module", "webgl");
        task.EnvImports = [item];
        task.RawWasmOutput = true;

        Assert.True(task.Execute());

        Assert.Equal([new RuntimeEnvImport("glClear", "webgl")], actor.Request!.EnvImports);
        Assert.True(actor.Request.RawWasmOutput);
    }

    [Theory]
    [InlineData("compact")]
    [InlineData("Boehm")]
    [InlineData("tcms")]
    [InlineData(" ")]
    public void RejectsNoncanonicalCollectorBeforeMaterialization(string value)
    {
        var actor = new RecordingMaterializer(Materialization());
        var build = new RecordingBuildEngine();
        var task = Create(actor, build);
        task.GarbageCollector = value;
        Assert.False(task.Execute());
        Assert.Null(actor.Request);
        Assert.Empty(task.RuntimeModules);
        Assert.Single(build.Errors);
    }

    [Theory]
    [InlineData("native%3Bentry")]
    [InlineData("native;entry")]
    [InlineData("native%253B;entry")]
    public void PublishesInternalExportNamesAsLiteralMetadata(string name)
    {
        var materialization = Materialization() with
        {
            InternalRuntimeExports = [new(name, 0)],
            InternalApplicationExports = [new("callback", 0)],
        };
        var task = Create(new RecordingMaterializer(materialization), new RecordingBuildEngine());

        Assert.True(task.Execute());

        var metadata = Assert.Single(task.RuntimeModules).GetMetadata("InternalRuntimeExports");
        Assert.Equal(System.Text.Json.JsonSerializer.Serialize(materialization.InternalRuntimeExports), metadata);
        Assert.Equal(
            System.Text.Json.JsonSerializer.Serialize(
                materialization.InternalApplicationExports),
            Assert.Single(task.RuntimeModules).GetMetadata(
                "InternalApplicationExports"));
    }

    [Fact]
    public void SuppliesEvaluatedNativeProviderMetadataToMaterialization()
    {
        var actor = new RecordingMaterializer(Materialization());
        var task = Create(actor, new RecordingBuildEngine());
        var item = new TaskItem("/package/native/wasm64/libmule.a");
        item.SetMetadata("NetWasmLibraryName", "mule");
        item.SetMetadata("WasmTarget", "wasm64");
        task.NativeLibraries = [item];
        task.NativeCallbackObjectPath = "/output/application.callbacks.o";

        Assert.True(task.Execute());

        var descriptor = Assert.Single(actor.Request!.NativeLibraries);
        Assert.Equal("mule", descriptor.LibraryName);
        Assert.Equal("wasm64", descriptor.Target);
        Assert.Equal(Path.GetFullPath("/package/native/wasm64/libmule.a"), descriptor.Path);
        Assert.Equal(
            "/output/application.callbacks.o",
            actor.Request.NativeCallbackObjectPath);
    }

    [Fact]
    public void InvalidNativeItemsFailBeforeMaterializationAndLeaveNoOutputs()
    {
        var actor = new RecordingMaterializer(Materialization());
        var build = new RecordingBuildEngine();
        var task = Create(actor, build);
        Assert.True(task.Execute());
        var previousRequest = actor.Request;
        task.NativeLibraries = [new TaskItem("/native/libmule.a")];

        Assert.False(task.Execute());

        Assert.Same(previousRequest, actor.Request);
        Assert.Empty(task.RuntimeModules);
        Assert.Contains("NativeLibrary", Assert.Single(build.Errors).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void DefaultConstructorComposesMaterializationCapability() =>
        Assert.NotNull(new RuntimeMaterializationTask());

    [Fact]
    public void PublishesMaterializedRuntimeMetadata()
    {
        var materialization = new RuntimeMaterialization(
            "wasm64",
            "/output/runtime.wasm",
            "digest",
            "netwasm.runtime.v1",
            "build-seam",
            "fingerprint",
            65_552,
            179_904,
            262_144,
            8_589_934_592,
            Metrics())
        { InternalRuntimeExports = [new("native", 0), new("__heap_base", 3)] };
        var actor = new RecordingMaterializer(materialization);
        var build = new RecordingBuildEngine();
        var task = Create(actor, build);
        task.Target = "wasm64";
        task.InitialHeapSizeBytes = "131072";
        task.MaximumMemorySizeBytes = "8589934592";

        Assert.True(task.Execute());

        var module = Assert.Single(task.RuntimeModules);
        Assert.Equal(materialization.OutputPath, module.ItemSpec);
        Assert.Equal("RuntimeModule", module.GetMetadata("Kind"));
        Assert.Equal("wasm64", module.GetMetadata("WasmTarget"));
        Assert.Equal("65552", module.GetMetadata("RuntimeGlobalBase"));
        Assert.Equal("179904", module.GetMetadata("HeapBase"));
        Assert.Equal("262144", module.GetMetadata("InitialMemorySizeBytes"));
        Assert.Equal("8589934592", module.GetMetadata("MaximumMemorySizeBytes"));
        Assert.Equal("digest", module.GetMetadata("Digest"));
        Assert.Equal("netwasm.runtime.v1", module.GetMetadata("RuntimeAbi"));
        Assert.Equal("build-seam", module.GetMetadata("BuildSeam"));
        Assert.Equal("fingerprint", module.GetMetadata("ToolchainFingerprint"));
        Assert.Equal("[{\"Name\":\"native\",\"Kind\":0},{\"Name\":\"__heap_base\",\"Kind\":3}]", module.GetMetadata("InternalRuntimeExports"));
        Assert.Equal(131_072, actor.Request?.InitialHeapSizeBytes);
        Assert.Equal(8_589_934_592, actor.Request?.MaximumMemorySizeBytes);
        Assert.Equal(RuntimeWasmOptimization.Oz, actor.Request?.Optimization);
        Assert.Equal("sdk-version", actor.Request?.BuildIdentity.SdkVersion);
        Assert.Equal("/output/cache", actor.Request?.CacheDirectory);
        Assert.Empty(build.Errors);
        Assert.Equal(
            "NetWasm cache: stage=runtime-materialization key=0123456789ab outcome=hit recomputed=false bytes=42 lookupMs=0.100 totalMs=0.200",
            Assert.Single(build.Messages).Message);
    }

    [Fact]
    public void PassesNoneOptimizationToMaterializer()
    {
        var actor = new RecordingMaterializer(Materialization());
        var task = Create(actor, new RecordingBuildEngine());
        task.Optimization = "None";

        Assert.True(task.Execute());
        Assert.Equal(RuntimeWasmOptimization.None, actor.Request?.Optimization);
    }

    [Theory]
    [InlineData("O0", RuntimeWasmOptimization.O0)]
    [InlineData("O1", RuntimeWasmOptimization.O1)]
    [InlineData("O2", RuntimeWasmOptimization.O2)]
    [InlineData("O3", RuntimeWasmOptimization.O3)]
    [InlineData("Os", RuntimeWasmOptimization.Os)]
    [InlineData("Oz", RuntimeWasmOptimization.Oz)]
    public void CanonicalizesOptimizationProperty(
        string value,
        RuntimeWasmOptimization expected)
    {
        var actor = new RecordingMaterializer(Materialization());
        var task = Create(actor, new RecordingBuildEngine());
        task.Optimization = value;

        Assert.True(task.Execute());
        Assert.Equal(expected, actor.Request?.Optimization);
    }

    [Theory]
    [InlineData("Fast")]
    [InlineData("Size")]
    public void ReportsInvalidOptimization(string optimization)
    {
        var build = new RecordingBuildEngine();
        var task = Create(new RecordingMaterializer(Materialization()), build);
        task.Optimization = optimization;

        Assert.False(task.Execute());
        Assert.Equal("NWPACK001: The NetWasm optimization property is invalid.",
            Assert.Single(build.Errors).Message);
    }

    [Fact]
    public void UsesManifestDefaultsWhenSizesAreEmpty()
    {
        var actor = new RecordingMaterializer(Materialization());
        var task = Create(actor, new RecordingBuildEngine());

        Assert.True(task.Execute());
        Assert.Null(actor.Request?.InitialHeapSizeBytes);
        Assert.Null(actor.Request?.MaximumMemorySizeBytes);
    }

    [Theory]
    [InlineData("-1")]
    [InlineData("not-a-number")]
    public void ReportsInvalidSize(string value)
    {
        var build = new RecordingBuildEngine();
        var task = Create(new RecordingMaterializer(Materialization()), build);
        task.InitialHeapSizeBytes = value;

        Assert.False(task.Execute());
        Assert.Empty(task.RuntimeModules);
        Assert.Equal("NWPACK001: A NetWasm memory size property is invalid.", Assert.Single(build.Errors).Message);
    }

    [Fact]
    public void ReportsMaterializationFailure()
    {
        var build = new RecordingBuildEngine();
        var task = Create(new ThrowingMaterializer(), build);

        Assert.False(task.Execute());
        Assert.Empty(task.RuntimeModules);
        var error = Assert.Single(build.Errors).Message;
        Assert.StartsWith("NWPACK001: System.InvalidOperationException: materialization failed", error, StringComparison.Ordinal);
        Assert.Contains("   at ", error, StringComparison.Ordinal);
    }

    [Fact]
    public void ConstructorRejectsMissingCapability()
    {
        Assert.Throws<ArgumentNullException>(() => new RuntimeMaterializationTask(
            null!, new NativeLibraryItemReader(), new RuntimeToolStampReader()));
        Assert.Throws<ArgumentNullException>(() => new RuntimeMaterializationTask(
            _ => new RecordingMaterializer(Materialization()), null!, new RuntimeToolStampReader()));
        Assert.Throws<ArgumentNullException>(() => new RuntimeMaterializationTask(
            _ => new RecordingMaterializer(Materialization()), new NativeLibraryItemReader(), null!));
    }

    [Fact]
    public void TheIdentityTellsBuildsOfTheLinkerAndOptimizerApart()
    {
        var actor = new RecordingMaterializer(Materialization());

        Assert.True(Create(actor, new RecordingBuildEngine()).Execute());

        Assert.Equal("/tools/wasm-ld|/tools/wasm-opt", actor.Request!.BuildIdentity.ToolStamps);
    }

    private sealed class PathStampReader : IRuntimeToolStampReader
    {
        public string Read(IEnumerable<string> toolPaths) => string.Join('|', toolPaths);
    }

    private static RuntimeMaterializationTask Create(
        IRuntimeModuleMaterializer materializer,
        IBuildEngine buildEngine) => Create(_ => materializer, buildEngine);

    private static RuntimeMaterializationTask Create(
        Func<string?, IRuntimeModuleMaterializer> materializers,
        IBuildEngine buildEngine) => new(materializers, new NativeLibraryItemReader(), new PathStampReader())
        {
            BuildEngine = buildEngine,
            ManifestPath = "/runtime/runtime-pack.json",
            RuntimeLayoutPath = "/output/runtime-layout.json",
            AssetRoot = "/runtime",
            WasmLdPath = "/tools/wasm-ld",
            WasmOptPath = "/tools/wasm-opt",
            WasmToolsNodePath = "/tools/node",
            WasmToolsCommandPath = "/tools/run-wasm-tools.mjs",
            WasmToolsModulePath = "/tools/wasm-tools.wasm",
            OutputPath = "/output/runtime.wasm",
            LogDirectory = "/output/logs",
            CacheDirectory = "/output/cache",
            ProjectDirectory = Path.GetFullPath("/project"),
            Target = "wasm32",
            SdkVersion = "sdk-version",
            CompilerVersion = "compiler-version",
            RuntimeVersion = "runtime-version",
            RuntimePackVersion = "runtime-pack-version",
            HostToolsPackageId = "host-tools",
            HostToolsPackageVersion = "host-tools-version",
            WasmLdVersion = "wasm-ld-version",
            WasmOptVersion = "wasm-opt-version",
            WasmToolsVersion = "wasm-tools-version",
            NodeVersion = "node-version",
        };

    private static RuntimeMaterialization Materialization() => new(
        "wasm32",
        "/output/runtime.wasm",
        "digest",
        "abi",
        "build",
        "fingerprint",
        16,
        91_984,
        196_608,
        2_147_483_648,
        Metrics());

    private static RuntimeMaterializationCacheMetrics Metrics() => new(
        "runtime-materialization",
        "0123456789ab",
        RuntimeMaterializationCacheOutcome.Hit,
        Recomputed: false,
        42,
        0.1,
        0.2);

    private sealed class RecordingMaterializer(RuntimeMaterialization result) : IRuntimeModuleMaterializer
    {
        public RuntimeMaterializationRequest? Request { get; private set; }

        public RuntimeMaterialization Materialize(RuntimeMaterializationRequest request)
        {
            Request = request;
            return result;
        }
    }

    private sealed class ThrowingMaterializer : IRuntimeModuleMaterializer
    {
        public RuntimeMaterialization Materialize(RuntimeMaterializationRequest request) =>
            throw new InvalidOperationException("materialization failed");
    }

    private sealed class RecordingBuildEngine : IBuildEngine
    {
        public List<BuildErrorEventArgs> Errors { get; } = [];
        public List<BuildMessageEventArgs> Messages { get; } = [];
        public int ColumnNumberOfTaskNode => 0;
        public bool ContinueOnError => false;
        public int LineNumberOfTaskNode => 0;
        public string ProjectFileOfTaskNode => string.Empty;

        public bool BuildProjectFile(
            string projectFileName,
            string[] targetNames,
            System.Collections.IDictionary globalProperties,
            System.Collections.IDictionary targetOutputs) => false;

        public void LogCustomEvent(CustomBuildEventArgs e)
        {
        }

        public void LogErrorEvent(BuildErrorEventArgs e) => Errors.Add(e);

        public void LogMessageEvent(BuildMessageEventArgs e) => Messages.Add(e);

        public void LogWarningEvent(BuildWarningEventArgs e)
        {
        }
    }
}
