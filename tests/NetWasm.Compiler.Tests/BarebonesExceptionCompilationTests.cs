// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.BarebonesPrograms;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// Exceptions in a barebones program: what a program catches and the order of its steps are C#'s, and the end of an exception's
// last catch deletes it, as in C++.
public sealed class BarebonesExceptionCompilationTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.None, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O2, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Os, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    public void ExceptionsAreCaughtAsOnDesktopAndDeleted(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "#nullable enable annotations\n" + File.ReadAllText(
            Path.Combine(assets.Root, "tests", "NetWasm.Compiler.Tests", "BarebonesExceptions.cs")) + """

            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int input) => BarebonesExceptions.Run(input);

                // What one program after another leaves behind: objects that no destructor ran for, and memory.
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "left")]
                public static int Left(int input)
                {
                    BarebonesExceptions.Run(input);
                    return BarebonesExceptions.Live * 100 + count();
                }

                [System.Runtime.InteropServices.DllImport("counting")] private static extern int count();
            }
            """, optimization, target);
        int[] inputs = [.. Enumerable.Range(0, BarebonesExceptions.Count).SelectMany(static program => Enumerable.Range(0, 5).Select(code => code << 5 | program))];

        var results = BarebonesModule.Call(compiled, assets.Directory,
            [.. inputs.SelectMany(static input => new object[][] { ["run", input], ["left", input] })]).Results;

        Assert.Equal(inputs.Select(static input => $"{input & 31} of {input >> 5}: {BarebonesExceptions.Run(input)}, 0 left"),
            inputs.Select((input, index) => $"{input & 31} of {input >> 5}: {results[2 * index]}, {results[2 * index + 1]} left"));
    }

    private const string Host = """
        using System;
        using System.Runtime.InteropServices;

        public class Error : Exception { public int Code; }
        public class Failing : Exception { ~Failing() => throw new Error(); }
        public static class Bad { public static int Value = Fail(); static Bad() { } private static int Fail() => throw new Error(); }

        public static unsafe class Entry
        {
            [DllImport("env"), WasmImportLinkage] private static extern int host(int value);
            [DllImport("counting")] private static extern int count();

            [UnmanagedCallersOnly(EntryPoint = "count")] public static int Count() => count();

            [UnmanagedCallersOnly(EntryPoint = "uncaught")]
            public static int Uncaught(int input) => input > 0 ? throw new Error { Code = input } : 1;

            // The host's exception is none of the program's, so no catch takes it.
            [UnmanagedCallersOnly(EntryPoint = "caught")]
            public static int Caught(int input)
            {
                try { return host(input); }
                catch (Exception) { return -1; }
            }

            // Its clean-ups run: this one stops the program.
            [UnmanagedCallersOnly(EntryPoint = "cleaned")]
            public static int Cleaned(int input)
            {
                try { return host(input); }
                finally { Stop(input); }
            }

            // It ends the exception that it replaces.
            [UnmanagedCallersOnly(EntryPoint = "leaves")]
            public static int Leaves(int input)
            {
                try { throw new Error(); }
                catch (Error) { return host(input); }
            }

            [UnmanagedCallersOnly(EntryPoint = "replaces")]
            public static int Replaces(int input)
            {
                try { throw new Error(); }
                finally { host(input); }
            }

            [UnmanagedCallersOnly(EntryPoint = "destroyed")]
            public static int Destroyed(int input)
            {
                try { try { if (input > 0) throw new Failing(); } catch (Failing) { } }
                catch (Error) { return 2; }
                return 1;
            }

            [UnmanagedCallersOnly(EntryPoint = "initialized")]
            public static int Initialized(int input)
            {
                try { return input > 0 ? Bad.Value : 1; }
                catch (Exception) { return 2; }
            }

            [UnmanagedCallersOnly(EntryPoint = "nothing")]
            public static int Nothing(int input)
            {
                Error error = input > 0 ? null : new Error();
                try { throw error; }
                catch (Error) { return 1; }
            }

            private static void Stop(int input) { if (input == 13) { int zero = input - 13; input /= zero; } }
        }
        """;

    // An exception that no catch takes leaves the module, a host's passes the catches and runs the clean-ups, and what has no
    // answer in a program without a runtime stops it: a destructor or a static constructor that throws, and a throw of null.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void WhatCSharpHasARuntimeForGoesToTheHostOrStops(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, Host, optimization);

        var apart = BarebonesModule.Call(compiled, assets.Directory,
            ["uncaught", 0], ["uncaught", 4], ["caught", 1], ["caught", 13], ["cleaned", 1], ["cleaned", 13],
            ["destroyed", 0], ["destroyed", 1], ["initialized", 0], ["initialized", 1], ["nothing", 0], ["nothing", 1]).Results;
        var together = BarebonesModule.CallTogether(compiled, assets.Directory, ["leaves", 13], ["count"], ["replaces", 13], ["count"]).Results;

        Assert.Equal(["1", "[object WebAssembly.Exception]", "6", "host", "6", "trap", "1", "trap", "1", "trap", "1", "trap"], apart);
        Assert.Equal(["host", "0", "host", "0"], together);
    }

    // Without a throw anywhere the module needs no support for exceptions, a clean-up is plain code and a host's exception passes
    // it by, as in C++ without exceptions. One throw anywhere turns the clean-ups on.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void OnlyAThrowMakesCleanUpsSeeAnException(FinalWasmOptimization optimization)
    {
        const string source = """
            using System.Runtime.InteropServices;
            public static class Entry
            {
                [DllImport("env"), WasmImportLinkage] private static extern int host(int value);
                public static int Run(int input) { GUARDED }
                private static void Stop(int input) { if (input == 13) { int zero = input - 13; input /= zero; } }
                private static void Hang() { while (true) { } }
            }
            """;
        const string guarded = "EXTRA try { return host(input); } finally { Stop(input); }";
        using var assets = TestAssets.Create();

        var plain = Module("int result = host(input); Stop(input); return result;");
        var cleaned = Module(guarded.Replace("EXTRA", "", StringComparison.Ordinal));
        var hangs = Module(guarded.Replace("EXTRA", "if (input == 99) Hang();", StringComparison.Ordinal));
        var throws = Module(guarded.Replace("EXTRA", "if (input == 99) throw new System.Exception();", StringComparison.Ordinal));

        const byte tags = 13;
        Assert.DoesNotContain(tags, BarebonesModule.Sections(plain));
        Assert.DoesNotContain(tags, BarebonesModule.Sections(cleaned));
        Assert.DoesNotContain(tags, BarebonesModule.Sections(hangs));
        Assert.Contains(tags, BarebonesModule.Sections(throws));
        if (optimization == FinalWasmOptimization.Oz) Assert.Equal(plain, cleaned);
        Assert.Equal(["6", "host"], Results(cleaned));
        Assert.Equal(["6", "trap"], Results(throws));

        byte[] Module(string body) => Compile(assets, source.Replace("GUARDED", body, StringComparison.Ordinal) + BarebonesModule.Exports, optimization)
            .ApplicationModule;

        string[] Results(byte[] module) => BarebonesModule.Call(module, assets.Directory, ["run", 1], ["run", 13]).Results;
    }

    // The optimizer finds that the throw never runs, so no object can be in flight when the clean-up calls a function that could throw.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AThrowThatNeverRunsLeavesTheCleanUps(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, """
            using System.Runtime.InteropServices;
            public static class Entry
            {
                private static int s_cleaned;
                [DllImport("env"), WasmImportLinkage] private static extern int host(int value);
                private static bool Never(int input) => false;
                public static int Run(int input)
                {
                    if (input == 0) return s_cleaned;
                    if (Never(input)) throw new System.Exception();
                    try { return host(input); } finally { s_cleaned += host(input - 10); }
                }
            }
            """ + BarebonesModule.Exports, optimization);

        Assert.Equal(["6", "host", "4"], BarebonesModule.CallTogether(compiled, assets.Directory, ["run", 1], ["run", 13], ["run", 0]).Results);
    }

    // A field that is already in a local is read again where a handler begins and after a catch has deleted the exception.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AFieldIsReadAgainInAHandlerAndAfterTheExceptionIsDeleted(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, """
            using NetWasm;
            public class Failure : System.Exception { ~Failure() => Entry.s_state = 7; }
            public class Node { public int Value; }
            public static class Entry
            {
                public static int s_state;
                private static void Fail(Node node, int input) { node.Value += 4; if (input > 1) throw new Failure(); }
                private static int Read(Node node, int input)
                {
                    s_state = input;
                    node.Value = input;
                    int read = s_state + node.Value;
                    try { node.Value = input + 1; s_state = 3; Fail(node, input); read += node.Value; }
                    catch (Failure) { read += 10 * node.Value + s_state; }
                    finally { read += 100 * node.Value; node.Value = 1; }
                    return read * 100 + s_state * 10 + node.Value;
                }
                public static int Run(int input)
                {
                    var node = new Node();
                    int read = Read(node, input);
                    node.Delete();
                    return read;
                }
            }
            """ + BarebonesModule.Exports, optimization);

        // 1: 2 + 6 + 600, nothing thrown. 2: 4 + 70 + 3 + 700, and the destructor has set the static field.
        Assert.Equal(["60831", "77771"], BarebonesModule.CallTogether(compiled, assets.Directory, ["run", 1], ["run", 2]).Results);
    }

    private static CompilationResult Compile(TestAssets assets, string source, FinalWasmOptimization optimization,
        WasmTarget target = WasmTarget.Wasm32)
    {
        var library = assets.CompileBarebonesLibrary();
        return BarebonesModule.Compile(assets.CompileSourceWithoutCoreLib("BarebonesExceptions", source, library), [library], optimization, target,
            BarebonesModule.CountingAllocator(assets, target));
    }
}
