// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: MIT

using System.Collections.Immutable;
using NetWasm.Runtime.Pack.Materialization;
using NetWasm.Runtime.Pack.Tests.TestSupport;
using NetWasm.Runtime.Pack.Planning;

namespace NetWasm.Runtime.Pack.Tests.Materialization;

public sealed class RuntimeModuleMaterializerTests
{
    [Theory]
    [InlineData("wasm32", null, RuntimeWasmOptimization.Oz)]
    [InlineData("wasm32", null, RuntimeWasmOptimization.O3)]
    [InlineData("wasm64", null, RuntimeWasmOptimization.Oz)]
    [InlineData("wasm64", null, RuntimeWasmOptimization.O3)]
    [InlineData("wasm32", "Compact", RuntimeWasmOptimization.Oz)]
    [InlineData("wasm32", "Compact", RuntimeWasmOptimization.O3)]
    [InlineData("wasm64", "Compact", RuntimeWasmOptimization.Oz)]
    [InlineData("wasm64", "Compact", RuntimeWasmOptimization.O3)]
    [InlineData("wasm32", "NetWasm", RuntimeWasmOptimization.Oz)]
    [InlineData("wasm32", "NetWasm", RuntimeWasmOptimization.O3)]
    [InlineData("wasm64", "NetWasm", RuntimeWasmOptimization.Oz)]
    [InlineData("wasm64", "NetWasm", RuntimeWasmOptimization.O3)]
    [InlineData("wasm32", "Bump", RuntimeWasmOptimization.Oz)]
    [InlineData("wasm32", "Bump", RuntimeWasmOptimization.O3)]
    [InlineData("wasm64", "Bump", RuntimeWasmOptimization.Oz)]
    [InlineData("wasm64", "Bump", RuntimeWasmOptimization.O3)]
    public void MaterializesAndValidatesTargetSpecificRuntime(string target, string? collector, RuntimeWasmOptimization mode)
    {
        using var directory = new TemporaryDirectory();
        var manifest = RuntimePackTestData.Manifest();
        var sourceLayout = new RuntimeLayout(2, target, 65_537);
        var calculatedLayout = RuntimePackTestData.Layout(target);
        var manifests = new RecordingManifestReader(manifest);
        var layouts = new RecordingLayoutReader(sourceLayout);
        var calculator = new RecordingLayoutCalculator(calculatedLayout);
        var assets = new RecordingAssetVerifier();
        var arguments = new RecordingArgumentBuilder(["link"]);
        var optimization = new RecordingOptimizationArgumentBuilder(["optimize"]);
        var commands = new RecordingCommandInvoker();
        var materializer = Materializer(
            manifests,
            layouts,
            calculator,
            assets,
            arguments,
            optimization,
            commands,
            new Sha256ArtifactDigestCalculator());
        var request = Request(directory, target) with
        {
            GarbageCollector = collector,
            Optimization = mode,
            InitialHeapSizeBytes = 131_072,
            MaximumMemorySizeBytes = calculatedLayout.MaximumMemorySizeBytes,
            MaximumThreads = 3,
        };

        var capability = Assert.IsAssignableFrom<IRuntimeModuleMaterializer>(materializer);
        var result = capability.Materialize(request);

        var profilePath = mode == RuntimeWasmOptimization.O3 ? "speed/" : string.Empty;
        Assert.Equal(target, result.Target);
        Assert.Equal(collector ?? "Compact", result.GarbageCollector);
        Assert.EndsWith($"{target}/{result.GarbageCollector.ToLowerInvariant()}/{profilePath}libnetwasm-runtime.a", Portable(assets.Verifications[0].Path),
            StringComparison.Ordinal);
        Assert.EndsWith($"{target}/{result.GarbageCollector.ToLowerInvariant()}/{profilePath}libgc.a", Portable(assets.Verifications[1].Path),
            StringComparison.Ordinal);
        Assert.Equal(Path.GetFullPath(request.OutputPath), result.OutputPath);
        Assert.Equal(new Sha256ArtifactDigestCalculator().Calculate(request.OutputPath), result.Sha256);
        Assert.Equal(manifest.RuntimeAbi, result.RuntimeAbi);
        Assert.Equal(manifest.Provenance.BuildSeam, result.BuildSeam);
        Assert.Equal(manifest.Provenance.ToolchainFingerprint, result.ToolchainFingerprint);
        Assert.Equal(calculatedLayout.RuntimeGlobalBase, result.RuntimeGlobalBase);
        Assert.Equal(calculatedLayout.HeapBase, result.HeapBase);
        Assert.Equal(calculatedLayout.InitialMemorySizeBytes, result.InitialMemorySizeBytes);
        Assert.Equal(calculatedLayout.MaximumMemorySizeBytes, result.MaximumMemorySizeBytes);
        Assert.Equal(request.ManifestPath, manifests.Path);
        Assert.Equal(request.RuntimeLayoutPath, layouts.Path);
        Assert.Equal(request.InitialHeapSizeBytes, calculator.Request?.InitialHeapSizeBytes);
        Assert.Equal(request.MaximumMemorySizeBytes, calculator.Request?.MaximumMemorySizeBytes);
        Assert.Equal(9, assets.Verifications.Count);
        Assert.EndsWith($"{target}/system-libraries/libc.a", Portable(assets.Verifications[3].Path),
            StringComparison.Ordinal);
        Assert.EndsWith($"{target}/system-libraries/libc++-wasmexcept.a", Portable(assets.Verifications[4].Path), StringComparison.Ordinal);
        Assert.EndsWith($"{target}/libnetwasm-emscripten-support.a", Portable(assets.Verifications[6].Path), StringComparison.Ordinal);
        Assert.EndsWith($"{target}/libnetwasm-emscripten-stand-ins.a", Portable(assets.Verifications[7].Path), StringComparison.Ordinal);
        Assert.Equal(request.OutputPath, arguments.Request?.OutputPath);
        Assert.Equal(3, commands.Commands.Count);
        var link = commands.Commands[0];
        Assert.Equal(request.WasmLdPath, link.ExecutablePath);
        Assert.Equal(["link"], link.Arguments.ToArray());
        Assert.EndsWith("runtime-link.log", link.LogPath, StringComparison.Ordinal);
        var optimize = commands.Commands[1];
        Assert.Equal(request.WasmOptPath, optimize.ExecutablePath);
        Assert.Equal(["optimize"], optimize.Arguments.ToArray());
        Assert.Equal(3, optimize.MaximumThreads);
        Assert.EndsWith("runtime-optimize.log", optimize.LogPath, StringComparison.Ordinal);
        var validation = commands.Commands[2];
        Assert.Equal(request.WasmToolsNodePath, validation.ExecutablePath);
        Assert.Equal("--disable-warning=ExperimentalWarning", validation.Arguments[0]);
        Assert.Equal(request.WasmToolsCommandPath, validation.Arguments[1]);
        Assert.Equal(request.WasmToolsModulePath, validation.Arguments[2]);
        Assert.Equal("validate", validation.Arguments[3]);
        Assert.Equal(Path.GetFullPath(request.OutputPath), validation.Arguments[4]);
        Assert.EndsWith("runtime-validate.log", validation.LogPath, StringComparison.Ordinal);
    }

    [Fact]
    public void NoneSkipsRuntimeOptimization()
    {
        using var directory = new TemporaryDirectory();
        var commands = new RecordingCommandInvoker();
        var materializer = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(2, "wasm32", 0)),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            commands,
            new Sha256ArtifactDigestCalculator());

        materializer.Materialize(Request(directory, "wasm32") with
        {
            Optimization = RuntimeWasmOptimization.None,
            WasmOptPath = string.Empty,
        });

        Assert.Equal(2, commands.Commands.Count);
        Assert.DoesNotContain(commands.Commands,
            command => command.LogPath.EndsWith("runtime-optimize.log", StringComparison.Ordinal));
    }

    [Fact]
    public void ANativeWasmToolsValidatesInPlaceOfTheWasiOne()
    {
        using var directory = new TemporaryDirectory();
        var commands = new RecordingCommandInvoker();
        var materializer = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(2, "wasm32", 0)),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            commands,
            new Sha256ArtifactDigestCalculator());
        var request = Request(directory, "wasm32") with { NativeWasmToolsPath = "/tools/wasm-tools" };

        materializer.Materialize(request);

        var validation = commands.Commands[^1];
        Assert.Equal("/tools/wasm-tools", validation.ExecutablePath);
        Assert.Equal(["validate", Path.GetFullPath(request.OutputPath), "--features", "all"],
            validation.Arguments.ToArray());
        Assert.EndsWith("runtime-validate.log", validation.LogPath, StringComparison.Ordinal);
    }

    // NetWasmGen finds an older object's newer ones through the stores the program records, so it is linked
    // only with a program that says it records them.
    [Theory]
    [InlineData("wasm32", RuntimeWasmOptimization.Oz)]
    [InlineData("wasm64", RuntimeWasmOptimization.O3)]
    public void MaterializesNetWasmGenForAProgramThatRecordsItsReferenceStores(string target, RuntimeWasmOptimization mode)
    {
        using var directory = new TemporaryDirectory();
        var assets = new RecordingAssetVerifier();
        var materializer = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(2, target, 65_537)
            {
                RuntimeFeatures = ["finalization", "reference-write-barrier"],
            }),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout(target)),
            assets,
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            new RecordingCommandInvoker(),
            new Sha256ArtifactDigestCalculator());

        var result = materializer.Materialize(Request(directory, target) with
        {
            GarbageCollector = "NetWasmGen",
            Optimization = mode,
        });

        Assert.Equal("NetWasmGen", result.GarbageCollector);
        var profilePath = mode == RuntimeWasmOptimization.O3 ? "speed/" : string.Empty;
        Assert.EndsWith($"{target}/netwasmgen/{profilePath}libgc.a", Portable(assets.Verifications[1].Path), StringComparison.Ordinal);
    }

    public static TheoryData<string> ProgramsThatDoNotRecord() => ["no features", "none recorded", "other features"];

    [Theory]
    [MemberData(nameof(ProgramsThatDoNotRecord))]
    public void RejectsNetWasmGenForAProgramCompiledForAnotherCollector(string program)
    {
        using var directory = new TemporaryDirectory();
        var layout = new RuntimeLayout(2, "wasm32", 65_537);
        if (program == "none recorded") layout = layout with { RuntimeFeatures = [] };
        if (program == "other features") layout = layout with { RuntimeFeatures = ["finalization", "random-seed"] };
        var commands = new RecordingCommandInvoker();
        var materializer = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(layout),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            commands,
            new Sha256ArtifactDigestCalculator());

        var exception = Assert.Throws<InvalidTaskInputException>(() =>
            materializer.Materialize(Request(directory, "wasm32") with { GarbageCollector = "NetWasmGen" }));

        Assert.Equal(RuntimeGarbageCollectors.UnrecordedWritesMessage, exception.Message);
        Assert.Contains("NetWasmGarbageCollector", exception.Message, StringComparison.Ordinal);
        Assert.Empty(commands.Commands);
        // Every other collector takes the same program.
        foreach (var collector in new[] { "Compact", "NetWasm", "Bump" })
            RuntimeGarbageCollectors.RequireProgramFor(collector, layout.RuntimeFeatures);
    }

    [Fact]
    public void RejectsLayoutTargetMismatch()
    {
        using var directory = new TemporaryDirectory();
        var materializer = Create(new RuntimeLayout(2, "wasm64", 0));
        var exception = Assert.Throws<InvalidOperationException>(() =>
            materializer.Materialize(Request(directory, "wasm32")));
        Assert.Equal("The NetWasm runtime layout target does not match the requested target.", exception.Message);
    }

    [Fact]
    public void CallbackOnlyLayoutSelectsNativeMaterialization()
    {
        using var directory = new TemporaryDirectory();
        var callbackSupport = RuntimePackTestData.CallbackSupport();
        var native = new RecordingNativeMaterializer();
        var materializer = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(4, "wasm32", 65_537)
            {
                NativeCallbackSupport = callbackSupport,
            }),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            new RecordingCommandInvoker(),
            new Sha256ArtifactDigestCalculator(),
            nativeModules: native);
        var request = Request(directory, "wasm32") with
        {
            NativeCallbackObjectPath = directory.PathTo(
                "application.callbacks.o"),
        };

        var result = materializer.Materialize(request);

        Assert.Same(native.Result, result);
        Assert.Same(callbackSupport,
            native.Request?.SourceLayout.NativeCallbackSupport);
        Assert.Empty(native.Request!.SourceLayout.NativeImports);
    }

    // Imports of the C library are runtime exports: a program with no other native import keeps the runtime path,
    // exports them and removes the exports again once linked.
    [Fact]
    public void CLibraryImportsStayOnTheRuntimePathAsInternalExports()
    {
        using var directory = new TemporaryDirectory();
        var arguments = new RecordingArgumentBuilder(["link"]);
        var materializer = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(4, "wasm32", 65_537)
            {
                RuntimeFeatures = [],
                NativeImports = [CLibraryImport("log10"), CLibraryImport("cbrt")],
            }),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
            new RecordingAssetVerifier(),
            arguments,
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            new RecordingCommandInvoker(),
            new Sha256ArtifactDigestCalculator());

        var result = materializer.Materialize(Request(directory, "wasm32"));

        Assert.Equal(["cbrt", "log10"], arguments.Request!.SystemExports.ToArray());
        Assert.Empty(arguments.Request.NativeBindings);
        Assert.Equal([new RuntimeLinkExport("cbrt", 0), new("log10", 0)], result.InternalRuntimeExports.ToArray());
    }

    [Fact]
    public void NativeMaterializationReceivesCLibraryImportsAsSystemExports()
    {
        using var directory = new TemporaryDirectory();
        var native = new RecordingNativeMaterializer();
        var sample = new RuntimeNativeImport("libsample", "sample_value", [RuntimeNativeValueType.I32],
            RuntimeNativeValueType.I32);
        var materializer = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(4, "wasm32", 65_537)
            {
                NativeImports = [CLibraryImport("cbrt"), sample],
            }),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            new RecordingCommandInvoker(),
            new Sha256ArtifactDigestCalculator(),
            nativeModules: native);

        var result = materializer.Materialize(Request(directory, "wasm32"));

        Assert.Same(native.Result, result);
        Assert.Equal([sample], native.Request!.SourceLayout.NativeImports.ToArray());
        Assert.Equal(["cbrt"], native.Request.SystemExports.ToArray());
    }

    // Every archive of a link is checked, also the one that differs between a plain core module and the others.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ADamagedPlatformArchiveIsNotLinked(bool plainCoreModule)
    {
        using var directory = new TemporaryDirectory();
        var platform = RuntimePackTestData.Manifest().TargetLookup[("wasm32", "Compact")].PlatformArchives!;
        var linked = plainCoreModule ? platform.NoWasi : platform.Wasi;
        var commands = new RecordingCommandInvoker();
        var materializer = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(4, "wasm32", 65_537)),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
            new RejectingAssetVerifier(Path.GetFileName(linked.Path)),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            commands,
            new Sha256ArtifactDigestCalculator());

        Assert.Throws<InvalidOperationException>(() =>
            materializer.Materialize(Request(directory, "wasm32") with { PlainCoreModule = plainCoreModule }));

        Assert.NotEqual(platform.NoWasi.Path, platform.Wasi.Path);
        Assert.Empty(commands.Commands);
    }

    // Only raw output that NetWasm's JavaScript host runs gives up runtime exports.
    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, false)]
    [InlineData(true, true, false)]
    public void OnlyAJavaScriptHostsModuleDropsRuntimeExports(bool raw, bool plainCoreModule, bool drops)
    {
        using var directory = new TemporaryDirectory();
        var materializer = Create(new RuntimeLayout(4, "wasm32", 65_537));

        var result = materializer.Materialize(
            Request(directory, "wasm32") with { RawWasmOutput = raw, PlainCoreModule = plainCoreModule });

        var names = result.InternalRuntimeExports.Select(export => export.Name).ToHashSet();
        Assert.Equal(drops, names.Contains("initialize"));
        Assert.Equal(drops, names.Contains("emscripten_stack_get_current"));
        Assert.Equal(drops ? 4 : 0, names.Count);
    }

    // Paths are compared with forward slashes, which every platform's own form can be written with.
    private static string Portable(string path) => path.Replace(Path.DirectorySeparatorChar, '/');

    private static RuntimeNativeImport CLibraryImport(string entryPoint) =>
        new(RuntimeSystemImportPartitioner.CLibrary, entryPoint, [RuntimeNativeValueType.F64],
            RuntimeNativeValueType.F64);

    [Fact]
    public void RejectsUnavailableTarget()
    {
        using var directory = new TemporaryDirectory();
        var materializer = Create(new RuntimeLayout(2, "wasm128", 0));
        var exception = Assert.Throws<InvalidOperationException>(() =>
            materializer.Materialize(Request(directory, "wasm128")));
        Assert.Equal("The requested NetWasm runtime target and collector pair is unavailable.", exception.Message);
    }

    [Fact]
    public void RejectsMissingRequest()
    {
        using var directory = new TemporaryDirectory();
        var materializer = Create(new RuntimeLayout(2, "wasm32", 0));
        Assert.Throws<ArgumentNullException>(() => materializer.Materialize(null!));
        Assert.Throws<ArgumentException>(() => materializer.Materialize(
            Request(directory, "wasm32") with { ManifestPath = "" }));
    }

    [Fact]
    public void RejectsUndefinedOptimizationBeforeInvokingCommands()
    {
        using var directory = new TemporaryDirectory();
        var commands = new RecordingCommandInvoker();
        var materializer = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(2, "wasm32", 0)),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            commands,
            new Sha256ArtifactDigestCalculator());

        Assert.Throws<ArgumentOutOfRangeException>(() => materializer.Materialize(
            Request(directory, "wasm32") with
            {
                Optimization = (RuntimeWasmOptimization)42,
            }));
        Assert.Empty(commands.Commands);
    }

    [Fact]
    public void RejectsIncompletePackagedSystemLibraryClosure()
    {
        using var directory = new TemporaryDirectory();
        var target = RuntimePackTestData.Target("wasm32") with
        {
            SystemLibraries = new(["libc.a"], []),
        };
        var manifest = RuntimePackTestData.Manifest() with
        {
            TargetLookup = RuntimePackTestData.Manifest().TargetLookup.SetItem((target.Target, target.GarbageCollector), target),
        };
        var commands = new RecordingCommandInvoker();
        var materializer = Materializer(
            new RecordingManifestReader(manifest),
            new RecordingLayoutReader(new RuntimeLayout(2, "wasm32", 0)),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            commands,
            new Sha256ArtifactDigestCalculator());

        var exception = Assert.Throws<InvalidOperationException>(() =>
            materializer.Materialize(Request(directory, "wasm32")));

        Assert.Equal(
            "The packaged Emscripten system-library closure is incomplete.",
            exception.Message);
        Assert.Empty(commands.Commands);
    }

    [Fact]
    public void SameDerivedLayoutUsesCacheAndSkipsAllRuntimeTools()
    {
        using var directory = new TemporaryDirectory();
        var request = Request(directory, "wasm32");
        var bytes = File.ReadAllBytes(request.OutputPath);
        var coldCommands = new RecordingCommandInvoker();
        var cold = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(2, "wasm32", 65_537)),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            coldCommands,
            new Sha256ArtifactDigestCalculator());

        var coldResult = cold.Materialize(request);
        Assert.Equal(RuntimeMaterializationCacheOutcome.Miss, coldResult.CacheMetrics.Outcome);
        Assert.True(coldResult.CacheMetrics.Recomputed);
        Assert.Equal(3, coldCommands.Commands.Count);
        File.Delete(request.OutputPath);

        var warmCommands = new RecordingCommandInvoker();
        var warm = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(2, "wasm32", 65_545)),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            warmCommands,
            new Sha256ArtifactDigestCalculator());

        var warmResult = warm.Materialize(request);

        Assert.Equal(RuntimeMaterializationCacheOutcome.Hit, warmResult.CacheMetrics.Outcome);
        Assert.False(warmResult.CacheMetrics.Recomputed);
        Assert.Empty(warmCommands.Commands);
        Assert.Equal(bytes, File.ReadAllBytes(request.OutputPath));
        Assert.Equal(coldResult.Sha256, warmResult.Sha256);
    }

    [Fact]
    public void DerivedLayoutBoundaryForcesRecomputation()
    {
        using var directory = new TemporaryDirectory();
        var request = Request(directory, "wasm32");
        var first = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(2, "wasm32", 65_537)),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            new RecordingCommandInvoker(),
            new Sha256ArtifactDigestCalculator());
        first.Materialize(request);
        var commands = new RecordingCommandInvoker();
        var changedLayout = RuntimePackTestData.Layout() with { RuntimeGlobalBase = 65_568 };
        var second = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(2, "wasm32", 65_553)),
            new RecordingLayoutCalculator(changedLayout),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            commands,
            new Sha256ArtifactDigestCalculator());

        var result = second.Materialize(request);

        Assert.Equal(RuntimeMaterializationCacheOutcome.Miss, result.CacheMetrics.Outcome);
        Assert.True(result.CacheMetrics.Recomputed);
        Assert.Equal(3, commands.Commands.Count);
    }

    [Fact]
    public void ChangedLayoutsReplaceOneTargetModeSlot()
    {
        using var directory = new TemporaryDirectory();
        var request = Request(directory, "wasm32");

        foreach (var runtimeGlobalBase in new long[] { 65_536, 131_072, 196_608, 262_144 })
        {
            var layout = RuntimePackTestData.Layout() with
            {
                RuntimeGlobalBase = runtimeGlobalBase,
                HeapBase = runtimeGlobalBase + 65_536,
            };
            var result = Materializer(
                new RecordingManifestReader(RuntimePackTestData.Manifest()),
                new RecordingLayoutReader(new RuntimeLayout(2, "wasm32", runtimeGlobalBase - 1)),
                new RecordingLayoutCalculator(layout),
                new RecordingAssetVerifier(),
                new RecordingArgumentBuilder(["link"]),
                new RecordingOptimizationArgumentBuilder(["optimize"]),
                new RecordingCommandInvoker(),
                new Sha256ArtifactDigestCalculator()).Materialize(request);

            Assert.Equal(RuntimeMaterializationCacheOutcome.Miss, result.CacheMetrics.Outcome);
            Assert.True(result.CacheMetrics.Recomputed);
            Assert.Single(Directory.EnumerateFiles(
                request.CacheDirectory,
                "*.nwcache",
                SearchOption.AllDirectories));
        }
    }

    [Fact]
    public void FailedReplacementPreservesThePreviousSlot()
    {
        using var directory = new TemporaryDirectory();
        var request = Request(directory, "wasm32");
        var originalLayout = RuntimePackTestData.Layout();
        Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(2, "wasm32", 65_537)),
            new RecordingLayoutCalculator(originalLayout),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            new RecordingCommandInvoker(),
            new Sha256ArtifactDigestCalculator()).Materialize(request);

        var changedLayout = originalLayout with { RuntimeGlobalBase = 131_072 };
        Assert.Throws<InvalidOperationException>(() => Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(2, "wasm32", 131_071)),
            new RecordingLayoutCalculator(changedLayout),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            new ThrowingCommandInvoker(),
            new Sha256ArtifactDigestCalculator()).Materialize(request));

        var warmCommands = new RecordingCommandInvoker();
        var result = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(2, "wasm32", 65_537)),
            new RecordingLayoutCalculator(originalLayout),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            warmCommands,
            new Sha256ArtifactDigestCalculator()).Materialize(request);

        Assert.Equal(RuntimeMaterializationCacheOutcome.Hit, result.CacheMetrics.Outcome);
        Assert.False(result.CacheMetrics.Recomputed);
        Assert.Empty(warmCommands.Commands);
        Assert.Single(Directory.EnumerateFiles(
            request.CacheDirectory,
            "*.nwcache",
            SearchOption.AllDirectories));
    }

    [Fact]
    public void CorruptEntryIsRecomputedAndReplaced()
    {
        using var directory = new TemporaryDirectory();
        var request = Request(directory, "wasm32");
        var cold = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(2, "wasm32", 65_537)),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            new RecordingCommandInvoker(),
            new Sha256ArtifactDigestCalculator());
        cold.Materialize(request);
        var cacheEntry = Assert.Single(Directory.EnumerateFiles(
            request.CacheDirectory,
            "*.nwcache",
            SearchOption.AllDirectories));
        File.WriteAllBytes(cacheEntry, [0]);
        var commands = new RecordingCommandInvoker();
        var retry = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(2, "wasm32", 65_537)),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            commands,
            new Sha256ArtifactDigestCalculator());

        var result = retry.Materialize(request);

        Assert.Equal(RuntimeMaterializationCacheOutcome.Corrupt, result.CacheMetrics.Outcome);
        Assert.True(result.CacheMetrics.Recomputed);
        Assert.Equal(3, commands.Commands.Count);
        Assert.Equal(
            RuntimeMaterializationCacheOutcome.Hit,
            new RuntimeMaterializationCacheReader().Read(
                request.CacheDirectory,
                new RuntimeMaterializationCacheSlot("wasm32", RuntimeWasmOptimization.Oz),
                CacheKeyFor(
                    request,
                    RuntimePackTestData.Manifest(),
                    RuntimePackTestData.Layout())).Outcome);
    }

    [Theory]
    [MemberData(nameof(OptionalCacheFailures))]
    public void CachePersistenceFailureKeepsValidatedRuntime(Exception failure)
    {
        using var directory = new TemporaryDirectory();
        var commands = new RecordingCommandInvoker();
        var materializer = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(2, "wasm32", 65_537)),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            commands,
            new Sha256ArtifactDigestCalculator(),
            cacheWriter: new ThrowingCacheWriter(failure));
        var request = Request(directory, "wasm32");

        var result = materializer.Materialize(request);

        Assert.True(File.Exists(request.OutputPath));
        Assert.Equal(new Sha256ArtifactDigestCalculator().Calculate(request.OutputPath), result.Sha256);
        Assert.Equal(RuntimeMaterializationCacheOutcome.Miss, result.CacheMetrics.Outcome);
        Assert.True(result.CacheMetrics.Recomputed);
        Assert.Equal(3, commands.Commands.Count);
    }

    [Fact]
    public void CacheInvariantFailureRemainsObservable()
    {
        using var directory = new TemporaryDirectory();
        var expected = new InvalidOperationException("cache invariant");
        var materializer = Materializer(
            new RecordingManifestReader(RuntimePackTestData.Manifest()),
            new RecordingLayoutReader(new RuntimeLayout(2, "wasm32", 65_537)),
            new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
            new RecordingAssetVerifier(),
            new RecordingArgumentBuilder(["link"]),
            new RecordingOptimizationArgumentBuilder(["optimize"]),
            new RecordingCommandInvoker(),
            new Sha256ArtifactDigestCalculator(),
            cacheWriter: new ThrowingCacheWriter(expected));

        var actual = Assert.Throws<InvalidOperationException>(() =>
            materializer.Materialize(Request(directory, "wasm32")));

        Assert.Same(expected, actual);
    }

    public static TheoryData<Exception> OptionalCacheFailures() => new()
    {
        new IOException("cache unavailable"),
        new UnauthorizedAccessException("cache denied"),
    };

    private static RuntimeModuleMaterializer Create(RuntimeLayout layout) => Materializer(
        new RecordingManifestReader(RuntimePackTestData.Manifest()),
        new RecordingLayoutReader(layout),
        new RecordingLayoutCalculator(RuntimePackTestData.Layout()),
        new RecordingAssetVerifier(),
        new RecordingArgumentBuilder(["link"]),
        new RecordingOptimizationArgumentBuilder(["optimize"]),
        new RecordingCommandInvoker(),
        new Sha256ArtifactDigestCalculator());

    private static RuntimeModuleMaterializer Materializer(
        IRuntimePackManifestReader manifests,
        IRuntimeLayoutReader layouts,
        IRuntimeMemoryLayoutCalculator memoryLayouts,
        IRuntimeAssetDigestVerifier assetDigests,
        IRuntimeLinkArgumentBuilder linkArguments,
        IRuntimeOptimizationArgumentBuilder optimizationArguments,
        ICommandInvoker commands,
        IArtifactDigestCalculator artifactDigests,
        IRuntimeMaterializationCacheWriter? cacheWriter = null,
        IRuntimeNativeModuleMaterializer? nativeModules = null) =>
        new(
            manifests,
            new RuntimePackTargetSelector(new RuntimeOptimizationPolicyResolver()),
            layouts,
            memoryLayouts,
            assetDigests,
            linkArguments,
            optimizationArguments,
            new RuntimeMaterializationCacheKeyBuilder(),
            new RuntimeMaterializationCacheReader(),
            cacheWriter ?? new RuntimeMaterializationCacheWriter(),
            new RuntimeArtifactPublisher(
                new Sha256ArtifactDigestCalculator(),
                new RuntimeArtifactWriter()),
            new RuntimeArtifactWriter(),
            new PassthroughInlineIntentWriter(),
            commands,
            artifactDigests,
            nativeModules ?? new RejectingNativeMaterializer(),
            new InlineLinkerCommands(),
            new RuntimeSystemImportPartitioner(),
            new RuntimeLinkExportPlanBuilder());

    // The link's arguments stay inline here; ResponseFileLinkerCommandFactoryTests covers the response file.
    private sealed class InlineLinkerCommands : ILinkerCommandFactory
    {
        public RuntimeCommand Create(string linkerPath, ImmutableArray<string> arguments, string logPath) =>
            new(linkerPath, arguments, logPath);
    }

    private sealed class PassthroughInlineIntentWriter : IRuntimeInlineIntentWriter
    {
        public byte[] Write(
            ReadOnlyMemory<byte> module,
            ImmutableArray<RuntimeFunctionInlineIntent> intents) => module.ToArray();
    }

    private sealed class RejectingNativeMaterializer : IRuntimeNativeModuleMaterializer
    {
        public RuntimeMaterialization Materialize(RuntimeNativeMaterializationRequest request) =>
            throw new InvalidOperationException("Unexpected native materialization in runtime-only test.");
    }

    private sealed class RecordingNativeMaterializer : IRuntimeNativeModuleMaterializer
    {
        public RuntimeMaterialization Result { get; } = new(
            "wasm32",
            "/runtime.wasm",
            RuntimePackTestData.Digest,
            "netwasm.runtime.v1",
            "test",
            "fingerprint",
            0,
            0,
            0,
            65_536,
            new("runtime-materialization", "0123456789ab",
                RuntimeMaterializationCacheOutcome.Miss, true, 0, 0, 0));

        public RuntimeNativeMaterializationRequest? Request { get; private set; }

        public RuntimeMaterialization Materialize(
            RuntimeNativeMaterializationRequest request)
        {
            Request = request;
            return Result;
        }
    }

    private static RuntimeMaterializationRequest Request(TemporaryDirectory directory, string target)
    {
        directory.WriteBytes("output/runtime.wasm", [0, 97, 115, 109]);
        return new(
            directory.PathTo("runtime-pack.json"),
            directory.PathTo("runtime-layout.json"),
            directory.Path,
            directory.PathTo("wasm-ld"),
            directory.PathTo("wasm-opt"),
            directory.PathTo("node"),
            directory.PathTo("run-wasm-tools.mjs"),
            directory.PathTo("wasm-tools.wasm"),
            directory.PathTo("output/runtime.wasm"),
            directory.PathTo("logs"),
            directory.PathTo("cache"),
            target,
            RuntimeWasmOptimization.Oz,
            null,
            null,
            new(
                "sdk-version",
                "compiler-version",
                "runtime-version",
                "runtime-pack-version",
                "host-tools",
                "host-tools-version",
                "wasm-ld-version",
                "wasm-opt-version",
                "wasm-tools-version",
                "node-version"));
    }

    private sealed class RecordingOptimizationArgumentBuilder(ImmutableArray<string> result) :
        IRuntimeOptimizationArgumentBuilder
    {
        public RuntimeOptimizationRequest? Request { get; private set; }

        public ImmutableArray<string> Build(RuntimeOptimizationRequest request)
        {
            Request = request;
            return result;
        }
    }

    private sealed class RecordingManifestReader(RuntimePackManifest result) : IRuntimePackManifestReader
    {
        public string? Path { get; private set; }

        public RuntimePackManifest Read(string path)
        {
            Path = path;
            return result;
        }
    }

    private sealed class RecordingLayoutReader(RuntimeLayout result) : IRuntimeLayoutReader
    {
        public string? Path { get; private set; }

        public RuntimeLayout Read(string path)
        {
            Path = path;
            return result;
        }
    }

    private sealed class RecordingLayoutCalculator(RuntimeMemoryLayout result) : IRuntimeMemoryLayoutCalculator
    {
        public RuntimeMemoryLayoutRequest? Request { get; private set; }

        public RuntimeMemoryLayout Calculate(RuntimeMemoryLayoutRequest request)
        {
            Request = request;
            return result;
        }
    }

    private sealed class RecordingAssetVerifier : IRuntimeAssetDigestVerifier
    {
        public List<(string Path, string Digest)> Verifications { get; } = [];

        public void Verify(string path, string expectedSha256) =>
            Verifications.Add((path, expectedSha256));
    }

    private sealed class RejectingAssetVerifier(string damaged) : IRuntimeAssetDigestVerifier
    {
        public void Verify(string path, string expectedSha256)
        {
            if (Path.GetFileName(path) == damaged) throw new InvalidOperationException("digest");
        }
    }

    private sealed class RecordingArgumentBuilder(ImmutableArray<string> result) : IRuntimeLinkArgumentBuilder
    {
        public RuntimeLinkRequest? Request { get; private set; }

        public ImmutableArray<string> Build(RuntimeLinkRequest request)
        {
            Request = request;
            return result;
        }
    }

    private sealed class RecordingCommandInvoker : ICommandInvoker
    {
        public List<RuntimeCommand> Commands { get; } = [];

        public void Invoke(RuntimeCommand command) => Commands.Add(command);
    }

    private sealed class ThrowingCommandInvoker : ICommandInvoker
    {
        public void Invoke(RuntimeCommand command) =>
            throw new InvalidOperationException("runtime command failed");
    }

    private sealed class ThrowingCacheWriter(Exception failure) : IRuntimeMaterializationCacheWriter
    {
        public void Write(
            string cacheDirectory,
            RuntimeMaterializationCacheSlot slot,
            RuntimeMaterializationCacheKey key,
            byte[] bytes,
            string sha256,
            RuntimeNativeCacheEvidence? nativeEvidence = null) => throw failure;
    }

    private static RuntimeMaterializationCacheKey CacheKeyFor(
        RuntimeMaterializationRequest request,
        RuntimePackManifest manifest,
        RuntimeMemoryLayout layout) =>
        new RuntimeMaterializationCacheKeyBuilder().Build(new RuntimeMaterializationCacheKeyRequest(
            request.BuildIdentity,
            manifest,
            manifest.Targets.Single(target => target.Target == request.Target &&
                target.GarbageCollector == (request.GarbageCollector ?? manifest.DefaultGarbageCollector)),
            layout,
            request.Optimization,
            ["link"],
            ["optimize"],
            request.AssetRoot,
            request.OutputPath));

}
