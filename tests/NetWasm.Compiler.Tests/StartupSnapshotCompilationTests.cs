// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ComponentModel.Snapshots;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A module that starts from a snapshot exports its runtime setup for the build to run, and its entry points only resume
// from what setup left. Module initializers and static constructors are the program's own code, so they still run in
// each instance. The test host runs the setup export where the product's link evaluates it.
public sealed class StartupSnapshotCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public static class Log
        {
            public static int Count;
            public static object First = new int[] { 1, 2, 3 };
        }

        public static class Lazy
        {
            public static readonly string Text = "lazy" + ++Log.Count;
        }

        public static class Startup
        {
            [ModuleInitializer]
            internal static void Start() => Log.Count += 10;
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var before = Log.Count;
                var text = Lazy.Text;
                object kept = null;
                for (var i = 0; i < 200; i++) kept = new byte[1000 + i];
                GC.Collect();
                return input + before * 1000 + text.Length * 100 + ((int[])Log.First)[2] + ((byte[])kept).Length % 2;
            }
        }
        """;

    // 5, then 10 from the module initializer, "lazy11", the array's 3 and an odd length.
    private const int Expected = 5 + 10 * 1000 + 6 * 100 + 3 + 1;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0, ManagedStartupSnapshot.Auto, false)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1, ManagedStartupSnapshot.Enabled, true)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3, ManagedStartupSnapshot.Enabled, true)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3, ManagedStartupSnapshot.Enabled, true)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3, ManagedStartupSnapshot.Disabled, false)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz, ManagedStartupSnapshot.Auto, false)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz, ManagedStartupSnapshot.Enabled, true)]
    public void TheSpeedLevelsLeaveSetupForTheBuild(
        WasmTarget target, FinalWasmOptimization optimization, ManagedStartupSnapshot snapshot, bool expected)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"StartupSnapshot_{target}_{optimization}_{snapshot}", Source);

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: target, Optimization: optimization,
            OptimizationOverrides: new(StartupSnapshot: snapshot)));

        Assert.Equal(expected, new WasmFunctionExportFinder().Finds(
            result.ApplicationModule, CanonicalAbiNames.StartupSnapshot(target)));
        Assert.Equal(expected, result.RuntimeFeatures.Contains(NetWasmRuntimeFeatureIds.StartupSnapshot));
        Assert.Equal(Expected, ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, 5, target, result.StaticDataEnd));
    }

    // Restoring a snapshot costs an instance a few page copies, more than the setup of a small program takes.
    [Theory]
    [InlineData(1, false)]
    [InlineData(400, true)]
    public void AutoSkipsAProgramWithFewTypes(int classes, bool expected)
    {
        using var assets = TestAssets.Create();
        var source = $$"""
            public abstract class Item { public abstract int Value(int x); }
            {{string.Join('\n', Enumerable.Range(0, classes).Select(i =>
                $"public sealed class C{i} : Item {{ public override int Value(int x) => x * {i + 2}; }}"))}}
            public static class EntryPoint
            {
                private static Item Make(int i) => i switch
                {
                    {{string.Join('\n', Enumerable.Range(0, classes).Select(i => $"{i} => new C{i}(),"))}}
                    _ => null,
                };

                public static int Run(int input) => Make(input).Value(21);
            }
            """;
        var assembly = assets.CompileOptimizedSource($"StartupSnapshotTypes_{classes}", source);

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32, Optimization: FinalWasmOptimization.O3));

        Assert.Equal(expected, new WasmFunctionExportFinder().Finds(
            result.ApplicationModule, CanonicalAbiNames.StartupSnapshot(WasmTarget.Wasm32)));
        Assert.Equal(42, ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32, result.StaticDataEnd));
    }
}
