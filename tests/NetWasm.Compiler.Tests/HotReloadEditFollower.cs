// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// Compiles the versions of a program one after the other, as dotnet watch does, and compares what the running one gives after each
// patch with a new start of a clean compile.
internal sealed class HotReloadEditFollower(HotReloadProgramRunner programs, string program)
{
    private readonly string _program = program;
    private readonly string _names = $"{program}.wasm.type-symbols";
    private readonly WholeCompileRecorder _wholeCompiles = new();

    // Served says of each edit whether the last compile served it, a whole one did, or the program started again.
    public void Follow(WasmTarget target, string name, string served, params string[] versions)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var running = Compile(assets, memory, target, versions[0]);
        List<byte[]> patches = [];
        List<int> fresh = [programs.Run(assets.Directory, target, running, [], 3, _names)[0]];
        List<string> outcomes = [], restarts = [];
        foreach (var version in versions.Skip(1))
        {
            var edit = Compile(assets, memory, target, version);
            outcomes.Add(edit.Patch is null ? "restart" : edit.PatchedLastCompile ? "last" : "whole");
            var started = programs.Run(assets.Directory, target, Compile(assets, new(), target, version), [], 3, _names)[0];
            if (edit.Patch is { } patch)
            {
                patches.Add(patch);
                fresh.Add(started);
            }
            else
            {
                restarts.Add(edit.RestartReason!);
                (running, patches, fresh) = (edit, [], [started]);
            }
        }

        Assert.Equal(fresh, programs.Run(assets.Directory, target, running, patches, 3, _names));
        Assert.True(served == string.Join(", ", outcomes), $"{name}: {string.Join(", ", outcomes)}; {string.Join("", _wholeCompiles.Declined.Select(static declined => declined.Account))}{string.Join("; ", restarts)}");
    }

    private ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target, string source)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory)
            .Replace(ServiceDescriptor.Singleton<IWholeCompileReporter>(_wholeCompiles)).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(new(assets.CompileSourceWithPortablePdb(_program, source), [assets.CoreLib],
            "EntryPoint", "Run", [new("run", "EntryPoint", "Run")], Target: target, Optimization: FinalWasmOptimization.O0, EmitTypeNames: true,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"), WitWorld: "netwasm:platform/platform@1.0.0")
        { HotReloadAssemblies = [_program], Collector = programs.Collector, IntermediateOutputPath = _program, CompiledUnits = true });
    }
}
