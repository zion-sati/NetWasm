// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A barebones module imports only what its program declares and exports its memory and the program's entry points, so every
// engine runs it without a NetWasm host.
public sealed class BarebonesInteropCompilationTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AModuleHoldsOnlyWhatTheProgramDeclares(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesInterop", """
            [DllImport("env", EntryPoint = "now"), WasmImportLinkage]
            private static extern int Now(int zone);

            [UnmanagedCallersOnly(EntryPoint = "later")]
            public static int Later(int minutes) => Now(minutes) * 2;

            [UnmanagedCallersOnly(EntryPoint = "scale")]
            public static double Scale(double value) => value * 1.5;

            [UnmanagedCallersOnly(EntryPoint = "nothing")]
            public static void Nothing() { }
            """, optimization);

        var run = BarebonesModule.Call(compiled, assets.Directory, ["later", 7], ["scale", 3], ["nothing"], ["later", 13]);

        // What the host throws reaches the host's own caller, as nothing in the program could catch it.
        Assert.Equal(["24", "4.5", "undefined", "host"], run.Results);
        Assert.Equal(["function env.now"], run.Imports);
        Assert.Equal(["function later", "function nothing", "function scale", "memory memory"], run.Exports.Order(StringComparer.Ordinal));
    }

    [Fact]
    public void AnAddIsOneFunctionAndAMemory()
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesAdd", """
            [UnmanagedCallersOnly(EntryPoint = "run")]
            public static int Run(int input) => input + 3;
            """, FinalWasmOptimization.Oz);

        Assert.Equal("10", BarebonesModule.Run(compiled, assets.Directory, 7));
        Assert.Equal("10", BarebonesModule.RunInWasmtime(compiled, assets.Directory, 7));
        // The header, its type, one function, the memory, two exports and the code: what the same Rust function compiles to.
        Assert.InRange(compiled.ApplicationModule.Length, 1, 55);
    }

    // A literal that is only tested for null is in no module; one that something reads is.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ALiteralNothingReadsTakesNoSpace(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesLiterals", """
            private static object s_kept;

            private static string Pick(int input) => input > 3 ? "tested-b" : input > 0 ? "tested-a" : null;

            [UnmanagedCallersOnly(EntryPoint = "direct")]
            public static int Direct(int input) => (object)(input > 0 ? "tested-c" : null) != null ? 1 : 0;

            [UnmanagedCallersOnly(EntryPoint = "inlined")]
            public static int Inlined(int input) => (object)Pick(input) == null ? 5 : 6;

            [UnmanagedCallersOnly(EntryPoint = "kept")]
            public static int Kept(int input)
            {
                string text = input > 0 ? "read" : null;
                s_kept = text;
                return s_kept is string ? 1 : 0;
            }
            """, optimization);

        var run = BarebonesModule.Call(compiled, assets.Directory,
            ["direct", 0], ["direct", 1], ["inlined", 0], ["inlined", 1], ["inlined", 4], ["kept", 0], ["kept", 1]);

        Assert.Equal(["0", "1", "5", "6", "6", "0", "1"], run.Results);
        Assert.True(Holds(compiled, "read"));
        Assert.False(Holds(compiled, "tested-c"));
        // Pick is inlined at O3 only, and elsewhere returns its literals.
        Assert.Equal(optimization != FinalWasmOptimization.O3, Holds(compiled, "tested-a"));
        Assert.Equal(optimization != FinalWasmOptimization.O3, Holds(compiled, "tested-b"));
    }

    // The stack holds each call's own block, and a program that uses all of it traps.
    [Theory]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    public void TheStackIsGivenBackAndItsEndTraps(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesStack", """
            [UnmanagedCallersOnly(EntryPoint = "repeat")]
            public static int Repeat(int times)
            {
                int sum = 0;
                for (int i = 0; i < times; i++) sum += Fill(i & 63, 0);
                return sum;
            }

            [UnmanagedCallersOnly(EntryPoint = "nest")]
            public static int Nest(int depth) => Fill(1, depth);

            private static int Fill(int value, int depth)
            {
                int* block = stackalloc int[1024];
                for (int i = 0; i < 1024; i++) block[i] += value;
                int below = depth > 0 ? Fill(value, depth - 1) : 0;
                return block[1023] + block[0] - value + below;
            }
            """, optimization, target);

        var run = BarebonesModule.Call(compiled, assets.Directory, ["repeat", 1000], ["nest", 100], ["nest", 1000]);

        Assert.Equal([$"{Enumerable.Range(0, 1000).Sum(static i => i & 63)}", "101", "trap"], run.Results);
    }

    // A loop whose sum lies in the stack may keep it in a register, but where the stack has run out its first access traps,
    // though no step before it touched the local and this one may store nothing. A stackalloc block would trap where it is
    // cleared; this local is not cleared, so only the loop touches it. Which steps store depends on the step's bits, so no
    // version of the loop goes without the store.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AStackThatRanOutTrapsInALoop(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesStackLoop", """
            [UnmanagedCallersOnly(EntryPoint = "sum")]
            public static int Sum(int depth, int steps, int stored) => Nest(depth, steps, stored);

            private struct Line { public long A, B, C, D, E, F, G, H; }

            private struct Page { public Line A, B, C, D, E, F, G, H; }

            private struct Block { public Page A, B, C, D, E, F, G, H; }

            [System.Runtime.CompilerServices.SkipLocalsInit]
            private static int Nest(int depth, int steps, int stored)
            {
                Block local;
                int* block = (int*)&local;
                if (depth > 0) return Nest(depth - 1, steps, stored) + 1;
                int seen = 0;
                for (int i = 0; i < steps; i++)
                {
                    if ((i & 1) == 0) continue;
                    seen ^= block[3] | 1;
                    if ((i & stored) != 0) block[3] += i;
                }
                return seen & 1;
            }
            """, optimization, declarations:
            "namespace System.Runtime.CompilerServices { public sealed class SkipLocalsInitAttribute : Attribute { } }\n");

        var run = BarebonesModule.Call(compiled, assets.Directory,
            ["sum", 1000, 0, 1], ["sum", 5, 6, 1], ["sum", 5, 6, 8], ["sum", 1000, 6, 1], ["sum", 1000, 6, 8]);

        // A stack that ran out without an access; three steps, each a one, under five calls; and the loop's accesses.
        Assert.Equal(["1000", "6", "6", "trap", "trap"], run.Results);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AModuleInitializerRunsWhenTheModuleIsInstantiated(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesInitializer", """
            private static int s_ready;

            [System.Runtime.CompilerServices.ModuleInitializer]
            internal static void Start() => s_ready += 40;

            [UnmanagedCallersOnly(EntryPoint = "run")]
            public static int Run(int input) => s_ready + input;
            """, optimization, WasmTarget.Wasm32, """
            namespace System.Runtime.CompilerServices { public sealed class ModuleInitializerAttribute : Attribute { } }

            """);

        Assert.Equal("47", BarebonesModule.Run(compiled, assets.Directory, 7));
    }

    // Each needs a library to link, a Type object, or a host NetWasm wrote.
    [Fact]
    public void EveryConstructThatNeedsARuntimeIsNamed()
    {
        using var assets = TestAssets.Create();

        var failure = Assert.Throws<CompilerException>(() => Compile(assets, "BarebonesRuntimeNeeds", """
            [DllImport("sqlite3", EntryPoint = "open")]
            private static extern int Open();

            [UnmanagedCallersOnly(EntryPoint = "run")]
            public static int Run(int input) => Open() + input;
            """, FinalWasmOptimization.Oz));

        Assert.Equal(DiagnosticCode.BarebonesConstruct, failure.Diagnostic.Code);
        Assert.Equal(
        [
            "Entry::Run: a call of Entry::Open, which [DllImport] takes from the native library 'sqlite3', " +
                "and the program links no library of that name: add its archive as a NativeLibrary item, " +
                "or add [WasmImportLinkage] to import the function from the module 'sqlite3'",
        ], BarebonesCompilationTests.Sites(failure).Order(StringComparer.Ordinal));
    }

    // A string literal is an object, so its type can be tested and cast without a runtime.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AnObjectsTypeIsReadWithoutARuntime(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesTypeTests", """
            private static object s_text = "text";

            private static object Pick(int input) => input > 0 ? s_text : null;

            [UnmanagedCallersOnly(EntryPoint = "test")]
            public static int Test(int input) => (Pick(input) is string ? 1 : 0) + (Pick(input) is IShape ? 2 : 0);

            [UnmanagedCallersOnly(EntryPoint = "cast")]
            public static int Cast(int input) => (string)Pick(input) is null ? 0 : 1;

            [UnmanagedCallersOnly(EntryPoint = "wrong")]
            public static int Wrong(int input) => (IShape)Pick(input) is null ? 0 : 1;
            """, optimization, WasmTarget.Wasm32, "public interface IShape { }\n");

        var run = BarebonesModule.Call(compiled, assets.Directory,
            ["test", 0], ["test", 1], ["cast", 0], ["cast", 1], ["wrong", 0], ["wrong", 1]);

        Assert.Equal(["0", "1", "0", "1", "0", "trap"], run.Results);
        Assert.Empty(run.Imports);
    }

    // Without the last character's high byte: wasm-opt leaves out the zeros a segment ends with, as memory starts zero.
    // What a referenced library exports is the program's, whichever way it is marked.
    [Fact]
    public void AReferencedLibrarysExportsAreTheProgramsOwn()
    {
        using var assets = TestAssets.Create();
        var system = assets.CompileSourceWithoutCoreLib("NetWasm.CoreLib",
            File.ReadAllText(Path.Combine(assets.Root, "src", "NetWasm.Barebones", "System.cs")));
        var native = assets.CompileSourceWithoutCoreLib("BarebonesNativeExports", """
            public static class NativeExports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")] public static int Run(int input) => input + 3;
            }
            """, system);
        var hosted = assets.CompileSourceWithoutCoreLib("BarebonesHostedExports", """
            namespace System.Runtime.InteropServices.JavaScript { public sealed class JSExportAttribute : System.Attribute { } }
            public static class HostedExports
            {
                [System.Runtime.InteropServices.JavaScript.JSExport] public static int Hosted(int input) => input + 4;
            }
            """, system);
        var program = assets.CompileSourceWithoutCoreLib("BarebonesProgram", "public static class Program { }", system);

        var compiled = BarebonesModule.Compile(program, [native, system], FinalWasmOptimization.Oz);
        var failure = Assert.Throws<CompilerException>(() =>
            BarebonesModule.Compile(program, [native, hosted, system], FinalWasmOptimization.Oz));

        Assert.Equal("10", BarebonesModule.Run(compiled, assets.Directory, 7));
        Assert.Contains("Hosted in BarebonesHostedExports is exported to a NetWasm host", failure.Message, StringComparison.Ordinal);
    }

    private static bool Holds(CompilationResult compiled, string text) =>
        compiled.ApplicationModule.AsSpan().IndexOf(System.Text.Encoding.Unicode.GetBytes(text).AsSpan()[..^1]) >= 0;

    private static CompilationResult Compile(TestAssets assets, string name, string members, FinalWasmOptimization optimization,
        WasmTarget target = WasmTarget.Wasm32, string declarations = "") => BarebonesModule.Compile(
        assets.CompileSourceWithoutCoreLib(name, "using System.Runtime.InteropServices;\n" + MinimalSystemLibraryCompilationTests.SystemLibrary +
            declarations + $"public static unsafe class Entry\n{{\n{members}\n}}\n"), [], optimization, target);
}
