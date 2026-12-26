// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A barebones module holds the native libraries it calls: the two share one memory, one stack and one function table, and
// call each other's functions by name and through pointers.
public sealed class BarebonesNativeLibraryCompilationTests
{
    private const string Library = """
        extern int managed_double(int);
        __attribute__((import_module("env"), import_name("now"))) int now(void);
        static int calls;
        static const int table[4] = {3, 5, 7, 11};
        typedef int (*op)(int);
        static int inc(int x) { return x + 1; }
        static int dec(int x) { return x - 1; }
        int native_add(int l, int r) { calls++; return l + r + table[calls & 3]; }
        int native_call(int v) { return managed_double(v) + 1; }
        int native_apply(op f, int v) { volatile int kept[8]; kept[v & 7] = v; return f(kept[v & 7]); }
        op native_pick(int k) { return k ? inc : dec; }
        int native_now(void) { return now(); }
        int native_sum(const int *values, long count) { int sum = 0; for (long i = 0; i < count; i++) sum += values[i]; return sum; }
        double native_scale(double value, float by, long long plus) { return value * by + plus; }
        """;

    private const string Program = """
        using System.Runtime.InteropServices;

        public static unsafe class Entry
        {
            private static int s_seed = 5;

            [DllImport("sample")] private static extern int native_add(int left, int right);
            [DllImport("sample")] private static extern int native_call(int value);
            [DllImport("sample")] private static extern int native_apply(delegate* unmanaged<int, int> function, int value);
            [DllImport("sample")] private static extern void* native_pick(int kind);
            [DllImport("sample", EntryPoint = "native_now")] private static extern int NativeNow();
            [DllImport("sample")] private static extern int native_sum(int* values, nint count);
            [DllImport("sample")] private static extern double native_scale(double value, float by, long plus);
            [DllImport("env", EntryPoint = "now"), WasmImportLinkage] private static extern int Now();

            [UnmanagedCallersOnly(EntryPoint = "managed_double")] public static int Double(int value) => value * 2;
            [UnmanagedCallersOnly] private static int Triple(int value) => value * 3;
            [UnmanagedCallersOnly] private static int Square(int value) => value * value;

            [UnmanagedCallersOnly(EntryPoint = "add")]
            public static int Add(int value) => native_add(value, s_seed) * 100 + native_add(value, s_seed);

            [UnmanagedCallersOnly(EntryPoint = "callback")]
            public static int Callback(int value) => native_call(value);

            [UnmanagedCallersOnly(EntryPoint = "apply")]
            public static int Apply(int value)
            {
                int* frame = stackalloc int[4];
                frame[value & 3] = value;
                return native_apply(value > 5 ? &Triple : &Square, value) + frame[value & 3];
            }

            [UnmanagedCallersOnly(EntryPoint = "pick")]
            public static int Pick(int kind) => ((delegate* unmanaged<int, int>)native_pick(kind))(100);

            [UnmanagedCallersOnly(EntryPoint = "host")]
            public static int Host() => NativeNow() * 10 + Now();

            [UnmanagedCallersOnly(EntryPoint = "sum")]
            public static int Sum(int count)
            {
                int* values = stackalloc int[count];
                for (int i = 0; i < count; i++) values[i] = i;
                return native_sum(values, count);
            }

            [UnmanagedCallersOnly(EntryPoint = "scale")]
            public static double Scale(double value) => native_scale(value, 1.5f, 1L << 33);

            [UnmanagedCallersOnly(EntryPoint = "deep")]
            public static int Deep(int depth)
            {
                int* frame = stackalloc int[1024];
                frame[depth & 1023] = depth;
                return depth == 0 ? 0 : native_apply(&DeepInC, depth) + (frame[depth & 1023] - depth);
            }

            [UnmanagedCallersOnly] private static int DeepInC(int depth) => ((delegate* unmanaged<int, int>)&Deep)(depth - 1) + 1;
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm64)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm64)]
    public void TheProgramAndItsLibraryCallEachOther(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, Program, optimization, target,
            ("sample", NativeTestArchive.Build(assets.Directory, "sample.c", Library, target)));

        var run = BarebonesModule.Call(compiled, assets.Directory,
            ["add", 10], ["callback", 4], ["apply", 4], ["apply", 9], ["pick", 0], ["pick", 1], ["host"], ["sum", 100], ["scale", 2],
            ["deep", 20], ["deep", 1000]);

        // The library counts its calls in its own static data. A stack the two run out of together traps.
        Assert.Equal(["2022", "9", "20", "36", "99", "101", "55", "4950", "8589934595", "20", "trap"], run.Results);
        Assert.Equal(["function env.now"], run.Imports);
        // What the library exports to the program is not the host's.
        Assert.Equal(
        [
            "function add", "function apply", "function callback", "function deep", "function host", "function managed_double",
            "function pick", "function scale", "function sum", "memory memory",
        ], run.Exports.Order(StringComparer.Ordinal));
    }

    // Constructors of static objects run before the program's own initializers, which may call the library.
    [Fact]
    public void ALibrarysConstructorsRunFirstAndLibrariesCallEachOther()
    {
        using var assets = TestAssets.Create();
        var counter = NativeTestArchive.Build(assets.Directory, "counter.cpp", """
            extern "C" int twice(int);
            struct Counter { int count; Counter() { count = twice(20) + 2; } } counter;
            extern "C" int count() { return counter.count++; }
            """, WasmTarget.Wasm32, "-fno-exceptions");
        var twice = NativeTestArchive.Build(assets.Directory, "twice.c", "int twice(int value) { return value * 2; }",
            WasmTarget.Wasm32, "-flto");
        var compiled = Compile(assets, """
            using System.Runtime.CompilerServices;
            using System.Runtime.InteropServices;

            public static class Entry
            {
                private static int s_first;

                [DllImport("counter")] private static extern int count();
                [ModuleInitializer] internal static void Start() => s_first = count();
                [UnmanagedCallersOnly(EntryPoint = "run")] public static int Run(int input) => s_first * 100 + count();
            }
            """, FinalWasmOptimization.Oz, WasmTarget.Wasm32, ("counter", counter), ("twice", twice));

        Assert.Equal("4243", BarebonesModule.Run(compiled, assets.Directory, 0));
        Assert.Equal("4243", BarebonesModule.RunInWasmtime(compiled, assets.Directory, 0));
    }

    // A C function is inlined as one of the program's own is, and nothing of the link is left.
    [Fact]
    public void ASmallLibraryFunctionCostsWhatACSharpOneDoes()
    {
        static string Source(string twice) => $$"""
            using System.Runtime.InteropServices;

            public static class Entry
            {
                {{twice}}
                [UnmanagedCallersOnly(EntryPoint = "run")] public static int Run(int input) => twice(input) + 1;
            }
            """;
        using var assets = TestAssets.Create();
        var archive = NativeTestArchive.Build(assets.Directory, "twice.c", "int twice(int value) { return value * 2; }", WasmTarget.Wasm32);

        var linked = Compile(assets, Source("[DllImport(\"twice\")] private static extern int twice(int value);"),
            FinalWasmOptimization.Oz, WasmTarget.Wasm32, ("twice", archive));
        var own = Compile(assets, Source("private static int twice(int value) => value * 2;"), FinalWasmOptimization.Oz, WasmTarget.Wasm32);

        Assert.Equal("43", BarebonesModule.Run(linked, assets.Directory, 21));
        Assert.Equal(own.ApplicationModule.Length, linked.ApplicationModule.Length);
    }

    // A library the program names and never calls leaves nothing behind.
    [Fact]
    public void ALibraryNothingCallsCostsNothing()
    {
        const string Source = """
            using System.Runtime.InteropServices;

            public static class Entry
            {
                [DllImport("sample")] private static extern int native_call(int value);
                [UnmanagedCallersOnly(EntryPoint = "run")] public static int Run(int input) => input + 1;
            }
            """;
        using var assets = TestAssets.Create();
        var archive = NativeTestArchive.Build(assets.Directory, "sample.c", Library, WasmTarget.Wasm32);

        Assert.Equal(Compile(assets, Source, FinalWasmOptimization.Oz, WasmTarget.Wasm32).ApplicationModule,
            Compile(assets, Source, FinalWasmOptimization.Oz, WasmTarget.Wasm32, ("sample", archive)).ApplicationModule);
    }

    [Theory]
    [InlineData("sample", "int absent(int value)", "'sample' does not define 'absent'")]
    [InlineData("sample", "long native_add(int value)",
        "'native_add' is declared as (i32) -> i64, and the native library 'sample' defines it as (i32, i32) -> i32")]
    [InlineData("sample", "int native_call(int value)", "use 'managed_double', which nothing defines")]
    [InlineData("other", "int native_add(int left, int right)", "add its archive as a NativeLibrary item")]
    public void AFunctionThatDoesNotLinkIsNamed(string library, string declaration, string expected)
    {
        using var assets = TestAssets.Create();
        var archive = NativeTestArchive.Build(assets.Directory, "sample.c", Library, WasmTarget.Wasm32);
        var name = declaration[(declaration.IndexOf(' ') + 1)..declaration.IndexOf('(')];
        var arguments = declaration.Contains(',') ? "input, input" : "input";

        var error = Assert.Throws<CompilerException>(() => Compile(assets, $$"""
            using System.Runtime.InteropServices;

            public static class Entry
            {
                [DllImport("{{library}}")] private static extern {{declaration}};
                [UnmanagedCallersOnly(EntryPoint = "run")] public static int Run(int input) => (int){{name}}({{arguments}});
            }
            """, FinalWasmOptimization.Oz, WasmTarget.Wasm32, ("sample", archive)));

        Assert.Contains(expected, error.Message, StringComparison.Ordinal);
    }

    private static CompilationResult Compile(TestAssets assets, string source, FinalWasmOptimization optimization, WasmTarget target,
        params (string Library, string Path)[] archives)
    {
        var library = assets.CompileSourceWithoutCoreLib("NetWasm.CoreLib",
            File.ReadAllText(Path.Combine(assets.Root, "src", "NetWasm.Barebones", "System.cs")));
        return BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesNativeLibrary", source, library), [library],
            optimization, target, archives);
    }
}
