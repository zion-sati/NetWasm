// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// An edit that adds nothing to the program but the first use of a runtime feature, or takes nothing away but the last one. The runtime
// is linked with a feature only for a module that lists it, so the module after the edit has to be the one a clean build writes.
public sealed class RuntimeFeatureEditTests(HotReloadProgramRunner programs)
{
    private const string Program = "RuntimeFeatureEditProgram";
    private const string InAnArray = "var other = value; var places = new int[2]; Bump(ref places[1]); return other + places[1];";
    private const string InALocal = "var other = value; var places = new int[2]; Bump(ref places[1]); Bump(ref other); return other + places[1];";
    private const string BesideAnother = "var other = value; var places = new int[2]; Bump(ref places[1]); return other + places[1] + Another(value);";
    private const string AsAnother = "var other = value; var places = new int[2]; Bump(ref places[1]); Bump(ref other); return other + places[1] + Another(value);";
    private const string NoHandle = "var text = \"kept\"; CanonicalAbi.ReleaseResourceHandle(0); return text.Length + value;";
    private const string Handle = "var text = \"kept\"; CanonicalAbi.ReleaseResourceHandle(CanonicalAbi.CreateResourceHandle(text)); return text.Length + value;";

    // The edit, what the build after it says, and whether the last compile serves the running app's patch or a whole one does.
    public static TheoryData<string, string, string, string> Edits { get; } = new()
    {
        { InAnArray, InALocal, "declined (the edit is the first to use value-frames of the runtime, which the last compile left out)", "last" },
        { InALocal, InAnArray, "declined (the edit removes the last use of value-frames of the runtime, which a full compile leaves out)", "last" },
        { BesideAnother, AsAnother, "patched 1 of the last compile's functions", "last" },
        { AsAnother, BesideAnother, "patched 1 of the last compile's functions", "last" },
        // Code makes a handle only through a method the program has for it.
        { NoHandle, Handle, "declined ([RuntimeFeatureEditProgram]EntryPoint::0x06000002 changed what it adds to the program)", "whole" },
        { Handle, NoHandle, "declined ([RuntimeFeatureEditProgram]EntryPoint::0x06000002 changed what it adds to the program)", "last" },
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void AnIncrementalBuildEqualsACleanOne(string before, string after, string account, string _)
    {
        using var assets = TestAssets.Create();
        var units = Path.Combine(assets.Directory, "obj");
        Compile(assets, before, units);

        var edited = Compile(assets, after, units);

        var report = File.ReadAllText(Path.Combine(units, "netwasm-units", "last-inputs.txt"));
        Assert.True(report.Contains($"early cutoff: {account}", StringComparison.Ordinal), report);
        var clean = Compile(assets, after, null);
        Assert.Equal(clean.RuntimeFeatures, edited.RuntimeFeatures);
        Assert.Equal(clean.ApplicationModule, edited.ApplicationModule);
        CompilerTestSupport.ValidateWithNode(edited.ApplicationModule, assets.Directory);
    }

    // Its runtime has every feature, so no edit needs another one.
    [Theory]
    [MemberData(nameof(Edits))]
    public void ARunningAppTakesTheEdit(string before, string after, string _, string served) =>
        new HotReloadEditFollower(programs, Program).Follow(WasmTarget.Wasm32, after, served, Source(before), Source(after));

    private static ModuleCompilationResult Compile(TestAssets assets, string body, string? units)
    {
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(new(assets.CompileSource(Program, Source(body)), [assets.CoreLib],
            "EntryPoint", "Run", [], Optimization: FinalWasmOptimization.O0)
        { IntermediateOutputPath = units, CompiledUnits = units is not null });
    }

    private static string Source(string body) => $$"""
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices.WebAssembly;
        public static class EntryPoint
        {
            public static int Run(int input) => Edited(input) + 1;

            private static int Edited(int value) { {{body}} }

            private static int Another(int value) { var own = value; Bump(ref own); return own; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Bump(ref int place) => place += 2;
        }
        """;
}
