// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using Xunit;

namespace NetWasm.Compiler.Tests;

// A static constructor runs before the first call of one of its class's static methods, also when that call comes from the host.
public sealed class HostCalledStaticConstructorTests
{
    private const string Source = """
        using System;
        using System.Runtime.InteropServices.JavaScript;
        using System.Threading.Tasks;

        public static class EntryPoint
        {
            static EntryPoint() => Console.WriteLine("EntryPoint's constructor");
            public static int Run(int input) { Console.WriteLine("Run"); return input; }
        }

        public static class Numbers
        {
            static Numbers() => Console.WriteLine("Numbers' constructor");
            [JSExport("add")] public static int Add(int value) { Console.WriteLine("Add"); return value + 1; }
        }

        public static class Converted
        {
            static Converted() => Console.WriteLine("Converted's constructor");
            [JSExport("maybe")] public static int Maybe(int? value) { Console.WriteLine("Maybe"); return value ?? 7; }
        }

        public static class Later
        {
            static Later() => Console.WriteLine("Later's constructor");
            [JSExport("later")] public static Task<int> Load(int value) { Console.WriteLine("Load"); return Task.FromResult(value); }
        }

        public static class Fields
        {
            private static readonly int Made = Make();
            private static int Make() { Console.WriteLine("Fields' initializer"); return 5; }
            [JSExport("untouched")] public static int Untouched(int value) { Console.WriteLine("Untouched"); return value; }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void TheHostsCallRunsItFirst(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("HostCalledStaticConstructor", Source);
        var result = NetWasmCompiler.Compile(CompilerTestSupport.CreateReactorOptions(assets, assembly, "EntryPoint", "Run") with
        {
            UseJavaScriptExportBoundary = true,
            Target = target,
            Optimization = optimization,
        });

        string Printed(string? export) => CompilerTestSupport.ExecuteWithStandardWasiNodeCapturingOutput(result.ApplicationModule, assets.Directory, 1,
            target, result.StaticDataEnd, entryExportName: export).ReplaceLineEndings("|");

        Assert.Equal("EntryPoint's constructor|Run|", Printed(null));
        Assert.Equal("Numbers' constructor|Add|", Printed("add"));
        Assert.Equal("Converted's constructor|Maybe|", Printed("maybe"));
        Assert.Equal("Later's constructor|Load|", Printed("later"));
        // Initial values alone are set by the first use of a static field.
        Assert.Equal("Untouched|", Printed("untouched"));
    }
}
