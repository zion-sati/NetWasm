// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.BarebonesPrograms;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.BarebonesLibraryProgram;

namespace NetWasm.Compiler.Tests;

// What the barebones library has for libraries that read and write documents.
public sealed class BarebonesDocumentCompilationTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.None, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O0, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm64)]
    public void ProgramsReturnWhatTheyReturnOnDesktop(FinalWasmOptimization optimization, WasmTarget target) =>
        AssertSame(nameof(BarebonesDocuments), BarebonesDocuments.Run, Inputs(BarebonesDocuments.Count), optimization, target);

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AnArenaDeletesWhatItOwns(FinalWasmOptimization optimization)
    {
        const string Source = """
            using System.Collections.Generic;
            using System.Runtime.InteropServices;
            using NetWasm;
            public sealed class Item(Arena arena, int number)
            {
                internal static int s_order;
                ~Item()
                {
                    s_order = s_order * 10 + number;
                    if (number > 5) arena.Own(new Item(arena, number - 5));
                }
            }
            public static class Exports
            {
                [DllImport("counting")] private static extern int count();

                // The numbers in the order in which the items are deleted.
                [UnmanagedCallersOnly(EntryPoint = "order")]
                public static int Order(int reset)
                {
                    Item.s_order = 0;
                    using (Arena arena = new Arena())
                    {
                        for (int number = 1; number < 4; number++) arena.Own(new Item(arena, number));
                        if (reset != 0) arena.Reset();
                        arena.Own(new Item(arena, 9));
                        arena.Own<Item>(null);
                    }
                    return Item.s_order;
                }

                // What is still allocated after an arena in the caller's memory that owns lists.
                [UnmanagedCallersOnly(EntryPoint = "left")]
                public static int Left(int lists)
                {
                    int before = count();
                    Arena arena = new Arena(stackalloc byte[200]);
                    for (int index = 0; index < lists; index++) arena.Own(new List<int>()).Add(index);
                    arena.Reset();
                    int emptied = count() - before;
                    for (int index = 0; index < lists; index++) arena.Own(new List<int>()).Add(index);
                    arena.Dispose();
                    return emptied * 100 + count() - before;
                }
            }
            """;
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesOwned", Source, optimization);

        Assert.Equal(["94321", "32194", "0", "0", "100"],
            BarebonesModule.Call(compiled, assets.Directory, ["order", 0], ["order", 1], ["left", 0], ["left", 3], ["left", 50]).Results);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void WhatAProgramMakesIsFreed(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesFreedDocuments", Shared(assets, nameof(BarebonesDocuments), """

            public static class Exports
            {
                [System.Runtime.InteropServices.DllImport("counting")] private static extern int count();
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "left")]
                public static int Left(int input)
                {
                    BarebonesDocuments.Run(input);
                    int before = count();
                    BarebonesDocuments.Run(input);
                    return count() - before;
                }
            }
            """), optimization);

        Assert.All(BarebonesModule.Call(compiled, assets.Directory,
                [.. Inputs(BarebonesDocuments.Count).Select(static input => new object[] { "left", input })]).Results,
            static left => Assert.Equal("0", left));
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void WhatThrowsInDotNetStopsTheProgram(FinalWasmOptimization optimization)
    {
        const string Source = """
            using System.Buffers;
            using System.Runtime.InteropServices;
            using NetWasm;
            public static class Exports
            {
                [UnmanagedCallersOnly(EntryPoint = "new")] public static int New(int capacity) => new ArrayBufferWriter<int>(capacity).Capacity;
                [UnmanagedCallersOnly(EntryPoint = "advance")]
                public static int Advance(int count) { var writer = new ArrayBufferWriter<int>(4); writer.Advance(count); return writer.WrittenCount; }
                [UnmanagedCallersOnly(EntryPoint = "span")]
                public static int Span(int size) { var writer = new ArrayBufferWriter<int>(4); writer.Advance(1); return writer.GetSpan(size).Length; }
                [UnmanagedCallersOnly(EntryPoint = "string")]
                public static int String(int length) => new Arena().String(length, out _).Length;
                [UnmanagedCallersOnly(EntryPoint = "own")]
                public static int Own(int there) { var arena = there == 0 ? default : new Arena(); arena.Own(new object()); return there; }
            }
            """;
        (string Export, int Right, int[] Wrong)[] cases =
        [
            ("new", 1, [0, -1, int.MaxValue]), ("advance", 4, [5, -1]), ("span", 3, [-1, int.MaxValue]), ("string", 5, [-1, int.MaxValue]), ("own", 1, [0]),
        ];
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesFailedWriter", Source, optimization);

        Assert.Equal(cases.SelectMany(static test => test.Wrong.Select(static _ => "trap").Prepend($"{test.Right}")),
            BarebonesModule.Call(compiled, assets.Directory,
                [.. cases.SelectMany(static test => test.Wrong.Prepend(test.Right).Select(value => new object[] { test.Export, value }))]).Results);
    }
}
