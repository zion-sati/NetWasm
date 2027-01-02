// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Correctness;
using NetWasm.Extensions.DependencyInjection;

[assembly: AssemblyFixture(typeof(NetWasm.Compiler.Tests.HotReloadProgramRunner))]

namespace NetWasm.Compiler.Tests;

// A hot-reload build linked with the native runtime that collects before every allocation, run by hot-reload-runner.mjs.
// A run may name the collector (NETWASM_CORPUS_COLLECTOR). A program is compiled for the collector it runs with, so every
// compile whose program runs here passes Collector on, as the SDK does with NetWasmGarbageCollector.
public sealed class HotReloadProgramRunner : IDisposable
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private static readonly JsonSerializerOptions Layout = new(Json) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    private readonly ServiceProvider _services = new ServiceCollection().AddSingleton(CompilerCorrectnessEnvironment.Discover())
        .AddSingleton<IQualifiedProcessRunner, QualifiedProcessRunner>().AddLinkedCorpusBuild().BuildServiceProvider();

    // The collector the programs run with; null for the default.
    internal RuntimeCollector? Collector => _services.GetRequiredService<LinkedCorpusToolEnvironment>().ProgramCollector;

    // Whether every program of this test run collects at every allocation.
    internal bool GcStress => _services.GetRequiredService<ILinkedCorpusToolPathsProvider>().Get().GcStress;

    public void Dispose() => _services.Dispose();

    // Runs the program, then again after each patch; returns every run's value. A newer build whose load patch is for the program
    // is what it starts as. A patch that comes while the program runs reaches it at the first look at the clock in the run after it.
    internal int[] Run(string directory, WasmTarget target, ModuleCompilationResult program, IReadOnlyList<byte[]> patches, int input,
        string? namesFile = null, ModuleCompilationResult? newer = null, bool collectsAtEveryAllocation = true, bool patchesWhileRunning = false)
    {
        Assert.Equal(newer?.LoadPatch!.Base, newer is null ? null : program.HotReloadBuild!.Id);
        // The runtime pack refuses to link the others.
        Assert.Equal(Collector is { HasGenerations: true }, program.RuntimeFeatures.Contains(NetWasmRuntimeFeatureIds.ReferenceWriteBarrier));
        var environment = _services.GetRequiredService<CompilerCorrectnessEnvironment>();
        var tools = _services.GetRequiredService<ILinkedCorpusToolPathsProvider>().Get();
        var targetName = target == WasmTarget.Wasm64 ? "wasm64" : "wasm32";
        var application = Write("reload.wasm", program.ApplicationModule);
        var manifest = Write("reload.manifest.json", JsonSerializer.SerializeToUtf8Bytes(program.InteropManifest, Json));
        var layout = JsonSerializer.SerializeToNode(new
        {
            schemaVersion = program.NativeCallbackSupport is null ? 3 : 4,
            target = targetName,
            applicationStaticDataEnd = program.StaticDataEnd,
            managedExecutableEntryPoint = (object?)null,
            runtimeFeatures = program.RuntimeFeatures.Order(StringComparer.Ordinal).ToArray(),
            importModules = Array.Empty<string>(),
            nativeImports = program.NativeImports,
        }, Layout)!;
        if (program.NativeCallbackSupport is { } callbacks)
        {
            layout["nativeCallbackSupport"] = JsonSerializer.SerializeToNode(new
            {
                fileName = Path.GetFileName(Write("reload.callbacks.o", callbacks.ObjectBytes)),
                callbacks.Sha256,
                callbacks.Callbacks,
                callbacks.TemporaryApplicationExports,
                callbacks.TemporaryRuntimeExports,
                callbacks.Trampolines,
                callbacks.AskingTrampolines,
            }, Layout);
        }
        var plan = _services.GetRequiredService<ILinkedCorpusBuildPlanFactory>().Create(new(environment.RepositoryRoot, directory, application,
            Write("reload.layout.json", JsonSerializer.SerializeToUtf8Bytes(layout)), target, CorpusWasmForm.Direct, tools, environment.ProcessTimeout, CollectsAtEveryAllocation: collectsAtEveryAllocation));
        _services.GetRequiredService<ILinkedCorpusBuildExecutor>().Execute(plan, TestContext.Current.CancellationToken);

        var run = _services.GetRequiredService<IQualifiedProcessRunner>().Run(new(tools.Node,
            [
                Path.Combine(environment.RepositoryRoot, "tests", "NetWasm.Compiler.Tests", "Correctness", "hot-reload-runner.mjs"),
                targetName, plan.OutputModulePath, manifest,
                (newer ?? program).MethodSymbols is { } symbols ? Write("reload.wasm.method-symbols", symbols.Bytes) : "",
                namesFile is not null ? Write(namesFile, (newer ?? program).TypeSymbols!.Bytes) : "",
                newer is not null ? Write("reload.load.wasm", newer.LoadPatch!.Module) : "",
                input.ToString(CultureInfo.InvariantCulture),
                .. patches.Select((patch, number) => (patchesWhileRunning ? "+" : "") + Write($"reload.patch{number}.wasm", patch)),
            ], environment.ProcessTimeout), TestContext.Current.CancellationToken);
        Assert.True(run.Succeeded, run.StandardError);
        return [.. run.StandardOutput.Split(',').Select(value => int.Parse(value, CultureInfo.InvariantCulture))];

        string Write(string name, byte[] bytes)
        {
            var path = Path.Combine(directory, name);
            File.WriteAllBytes(path, bytes);
            return path;
        }
    }
}
