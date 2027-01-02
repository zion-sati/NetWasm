// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

public sealed class ExportInitializationCompilationTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void RequestedExportCanBeTheFirstManagedEntryBoundaryInvoked(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "ExportInitializationFixture",
            """
            namespace ExportInitializationFixture;

            public sealed class Box(int value)
            {
                public int Value { get; } = value;
            }

            public static class EntryPoint
            {
                public static int Run(int input) => input;
                public static int Allocate(int input) => new Box(input).Value;
            }
            """);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "ExportInitializationFixture.EntryPoint",
            "Run",
            [new RequestedExport(
                "allocate",
                "ExportInitializationFixture.EntryPoint",
                "Allocate")],
            Target: target));

        Assert.Equal(41, ExecuteWithStandardWasiNode(
            compilation.ApplicationModule,
            assets.Directory,
            41,
            target,
            compilation.StaticDataEnd,
            entryExportName: "allocate"));
    }

    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void RuntimeRegistrationRemainsIdempotentAcrossPublicEntryBoundaries(WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource(
            "RepeatedExportInitializationFixture",
            """
            namespace RepeatedExportInitializationFixture;

            public sealed class Box(int value)
            {
                public int Value { get; } = value;
            }

            public static class EntryPoint
            {
                public static int Run(int input) => input;
                public static int Allocate(int input) => new Box(input).Value;
            }
            """);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly,
            [assets.CoreLib],
            "RepeatedExportInitializationFixture.EntryPoint",
            "Run",
            [new RequestedExport(
                "allocate",
                "RepeatedExportInitializationFixture.EntryPoint",
                "Allocate")],
            Target: target));

        Assert.Equal(41, ExecuteWithStandardWasiNode(
            compilation.ApplicationModule,
            assets.Directory,
            41,
            target,
            compilation.StaticDataEnd,
            environment: new Dictionary<string, string>(),
            timeZoneAssetPath: null,
            entryInvocationCount: 2,
            entryExportName: "allocate"));
    }

    // An optimized export asks whether the runtime has started before it calls the start, and one whose method does nothing
    // asks nothing. The dev loop's exports call it each time, since an edit replaces a method and not its export.
    [Theory]
    [InlineData(FinalWasmOptimization.O3, new[] { "is_initialized", "initialize" }, new string[0])]
    [InlineData(FinalWasmOptimization.Oz, new[] { "is_initialized", "initialize" }, new string[0])]
    [InlineData(FinalWasmOptimization.O0, new[] { "initialize" }, new[] { "initialize" })]
    public void AnExportStartsTheRuntimeOnlyWhereItMust(FinalWasmOptimization optimization, string[] allocate, string[] nothing)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ExportCallsFixture", """
            public sealed class Box(int value) { public int Value { get; } = value; }

            public static class EntryPoint
            {
                public static int Run(int input) => input;
                public static int Allocate(int input) => new Box(input).Value;
                public static void Nothing(int input) { }
            }

            // A call of its method runs the static constructor.
            public static class Constructed
            {
                static Constructed() => System.GC.KeepAlive(new Box(1));
                public static void Nothing() { }
            }
            """);

        var compilation = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run",
            [new RequestedExport("allocate", "EntryPoint", "Allocate"), new RequestedExport("nothing", "EntryPoint", "Nothing"),
                new RequestedExport("constructs", "Constructed", "Nothing")],
            Optimization: optimization));

        Assert.Equal(allocate, StartCalls(assets, compilation, "allocate"));
        Assert.Equal(nothing, StartCalls(assets, compilation, "nothing"));
        Assert.Equal(allocate, StartCalls(assets, compilation, "constructs"));
    }

    // The first call of an optimized export finds a runtime that is still to start, or one from a snapshot that is still to
    // read the environment.
    [Theory]
    [InlineData(FinalWasmOptimization.O3, ManagedStartupSnapshot.Disabled)]
    [InlineData(FinalWasmOptimization.O3, ManagedStartupSnapshot.Enabled)]
    [InlineData(FinalWasmOptimization.Oz, ManagedStartupSnapshot.Disabled)]
    [InlineData(FinalWasmOptimization.Oz, ManagedStartupSnapshot.Enabled)]
    public void AnOptimizedExportCanBeTheFirstCall(FinalWasmOptimization optimization, ManagedStartupSnapshot snapshot)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"FirstCallFixture_{optimization}_{snapshot}", """
            public sealed class Box(int value) { public int Value { get; } = value; }

            public static class EntryPoint
            {
                public static int Run(int input) => input;
                public static int Read(int input) =>
                    new Box(input).Value + (System.Environment.GetEnvironmentVariable("WORD") ?? "").Length;
            }
            """);

        var compilation = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run",
            [new RequestedExport("read", "EntryPoint", "Read")],
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0",
            Optimization: optimization,
            OptimizationOverrides: new(StartupSnapshot: snapshot)));

        Assert.Equal(45, ExecuteWithStandardWasiNode(
            compilation.ApplicationModule,
            assets.Directory,
            41,
            WasmTarget.Wasm32,
            compilation.StaticDataEnd,
            environment: new Dictionary<string, string> { ["WORD"] = "four" },
            timeZoneAssetPath: null,
            expectedEnvironmentReads: 1,
            expectedPreopenReads: 0,
            entryInvocationCount: 2,
            entryExportName: "read"));
    }

    // What the export's function calls for the runtime's start, by the last part of each name.
    private static string[] StartCalls(TestAssets assets, CompilationResult result, string export)
    {
        var module = Path.Combine(assets.Directory, "calls.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return [.. printed.StandardOutput.Split('\n')
            .SkipWhile(line => !line.StartsWith($"  (func $netwasm.export.{export} ", StringComparison.Ordinal))
            .Skip(1)
            .TakeWhile(static line => !line.StartsWith("  (func ", StringComparison.Ordinal))
            .Select(static line => line.Trim())
            .Where(static line => line.StartsWith("call $", StringComparison.Ordinal))
            .Select(static line => line.Split('.')[^1])
            .Where(static name => name is "is_initialized" or "initialize")];
    }
}
