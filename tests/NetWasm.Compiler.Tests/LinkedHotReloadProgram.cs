// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Globalization;
using System.Text.Json;
using System.Text.Json.Serialization;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Correctness;
using NetWasm.Extensions.DependencyInjection;

namespace NetWasm.Compiler.Tests;

// A hot-reload build linked with the native runtime that collects before every allocation, run by hot-reload-runner.mjs.
internal static class LinkedHotReloadProgram
{
    private static readonly JsonSerializerOptions Json = new() { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
    private static readonly JsonSerializerOptions Layout = new(Json) { Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) } };

    // Runs the program, then again after each patch; returns every run's value.
    public static int[] Run(string directory, WasmTarget target, ModuleCompilationResult program, IReadOnlyList<byte[]> patches, int input,
        string? namesFile = null)
    {
        var environment = CompilerCorrectnessEnvironment.Discover();
        using var services = new ServiceCollection().AddSingleton(environment)
            .AddSingleton<IQualifiedProcessRunner, QualifiedProcessRunner>().AddLinkedCorpusBuild().BuildServiceProvider();
        var tools = services.GetRequiredService<ILinkedCorpusToolPathsProvider>().Get();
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
        var plan = services.GetRequiredService<ILinkedCorpusBuildPlanFactory>().Create(new(environment.RepositoryRoot, directory, application,
            Write("reload.layout.json", JsonSerializer.SerializeToUtf8Bytes(layout)), target, CorpusWasmForm.Direct, tools, environment.ProcessTimeout, CollectsAtEveryAllocation: true));
        services.GetRequiredService<ILinkedCorpusBuildExecutor>().Execute(plan, TestContext.Current.CancellationToken);

        var run = services.GetRequiredService<IQualifiedProcessRunner>().Run(new(tools.Node,
            [
                Path.Combine(environment.RepositoryRoot, "tests", "NetWasm.Compiler.Tests", "Correctness", "hot-reload-runner.mjs"),
                targetName, plan.OutputModulePath, manifest,
                program.MethodSymbols is { } symbols ? Write("reload.wasm.method-symbols", symbols.Bytes) : "",
                namesFile is not null ? Write(namesFile, program.TypeSymbols!.Bytes) : "",
                input.ToString(CultureInfo.InvariantCulture),
                .. patches.Select((patch, number) => Write($"reload.patch{number}.wasm", patch)),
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
