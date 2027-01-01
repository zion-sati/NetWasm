// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.BarebonesPrograms;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.BarebonesLibraryProgram;

namespace NetWasm.Compiler.Tests;

// The collections keep their elements in memory of their own. BarebonesLibraryCompilationTests compares what they return with desktop.
public sealed class BarebonesCollectionCompilationTests
{
    [Theory]
    [InlineData(nameof(BarebonesCollections), BarebonesCollections.Count, FinalWasmOptimization.O0)]
    [InlineData(nameof(BarebonesCollections), BarebonesCollections.Count, FinalWasmOptimization.Oz)]
    [InlineData(nameof(BarebonesBuiltText), BarebonesBuiltText.Count, FinalWasmOptimization.O0)]
    [InlineData(nameof(BarebonesBuiltText), BarebonesBuiltText.Count, FinalWasmOptimization.Oz)]
    public void WhatAProgramMakesIsFreed(string program, int count, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesFreed", Shared(assets, program, $$"""

            public static class Exports
            {
                [System.Runtime.InteropServices.DllImport("counting")] private static extern int count();
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "left")]
                public static int Left(int input)
                {
                    {{program}}.Run(input);
                    int before = count();
                    {{program}}.Run(input);
                    return count() - before;
                }
            }
            """), optimization);

        Assert.All(BarebonesModule.Call(compiled, assets.Directory, [.. Inputs(count).Select(static input => new object[] { "left", input })]).Results,
            static left => Assert.Equal("0", left));
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void UsingFreesWhatACollectionHolds(FinalWasmOptimization optimization)
    {
        const string Source = """
            using System;
            using System.Collections.Generic;
            using System.Runtime.InteropServices;
            using System.Text;
            using NetWasm;
            public static class Exports
            {
                [DllImport("counting")] private static extern int count();
                [UnmanagedCallersOnly(EntryPoint = "used")]
                public static int Used(int length)
                {
                    int before = count();
                    using (var list = new List<int>()) for (int index = 0; index < length; index++) list.Add(index);
                    using (var map = new Dictionary<int, int>()) for (int index = 0; index < length; index++) map[index] = index;
                    using (var set = new HashSet<int>()) for (int index = 0; index < length; index++) set.Add(index);
                    using (var queue = new Queue<int>()) for (int index = 0; index < length; index++) queue.Enqueue(index);
                    using (var stack = new Stack<int>()) for (int index = 0; index < length; index++) stack.Push(index);
                    using (var text = new StringBuilder()) for (int index = 0; index < length; index++) text.Append($"{index},");
                    using (var arena = new Arena()) for (int index = 0; index < length; index++) arena.Span<byte>(index * 300);
                    return count() - before;
                }
                // How many blocks an arena in the caller's memory asks malloc for.
                [UnmanagedCallersOnly(EntryPoint = "blocks")]
                public static int Blocks(int length)
                {
                    int before = count();
                    using var arena = new Arena(stackalloc byte[200]);
                    arena.Span<byte>(length);
                    int blocks = count() - before;
                    arena.Reset();
                    arena.Span<byte>(length);
                    return blocks * 10 + count() - before;
                }
            }
            """;
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesUsed", Source, optimization);

        Assert.Equal(["0", "0", "0", "11"],
            BarebonesModule.Call(compiled, assets.Directory, [["used", 0], ["used", 9], ["blocks", 100], ["blocks", 300]]).Results);
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void WhatThrowsInDotNetStopsTheProgram(FinalWasmOptimization optimization)
    {
        const string Source = """
            using System.Collections.Generic;
            using System.Runtime.InteropServices;
            using System.Text;
            using NetWasm;
            public static class Exports
            {
                private static List<int> Three() => new List<int> { 5, 6, 7 };
                [UnmanagedCallersOnly(EntryPoint = "get")] public static int Get(int at) => Three()[at];
                [UnmanagedCallersOnly(EntryPoint = "set")] public static int Set(int at) { var list = Three(); list[at] = 1; return list.Count; }
                [UnmanagedCallersOnly(EntryPoint = "insert")] public static int Insert(int at) { var list = Three(); list.Insert(at, 1); return list.Count; }
                [UnmanagedCallersOnly(EntryPoint = "removeAt")] public static int RemoveAt(int at) { var list = Three(); list.RemoveAt(at); return list.Count; }
                [UnmanagedCallersOnly(EntryPoint = "remove")] public static int Remove(int at) { var list = Three(); list.RemoveRange(at, 2); return list.Count; }
                [UnmanagedCallersOnly(EntryPoint = "add")] public static int Add(int at) { var list = Three(); list.InsertRange(at, [1, 2]); return list.Count; }
                [UnmanagedCallersOnly(EntryPoint = "find")] public static int Find(int at) => Three().IndexOf(7, at);
                [UnmanagedCallersOnly(EntryPoint = "new")] public static int New(int capacity) => new List<int>(capacity).Capacity;
                [UnmanagedCallersOnly(EntryPoint = "capacity")] public static int Capacity(int capacity) { var list = Three(); list.Capacity = capacity; return list.Count; }
                [UnmanagedCallersOnly(EntryPoint = "count")] public static int Count(int count) { var list = Three(); CollectionsMarshal.SetCount(list, count); return list.Count; }
                [UnmanagedCallersOnly(EntryPoint = "loop")]
                public static int Loop(int at)
                {
                    var list = Three();
                    int sum = 0;
                    foreach (int value in list) { if (value == at) list.Add(1); sum += value; }
                    return sum;
                }
                private static Dictionary<int, int> Two() => new Dictionary<int, int> { { 1, 10 }, { 2, 20 } };
                private static Queue<int> Queued(int count) { var queue = new Queue<int>(); while (count-- > 0) queue.Enqueue(5); return queue; }
                private static Stack<int> Stacked(int count) { var stack = new Stack<int>(); while (count-- > 0) stack.Push(5); return stack; }
                [UnmanagedCallersOnly(EntryPoint = "key")] public static int Key(int key) => Two()[key];
                [UnmanagedCallersOnly(EntryPoint = "again")] public static int Again(int key) { var map = Two(); map.Add(key, 1); return map.Count; }
                [UnmanagedCallersOnly(EntryPoint = "text")] public static int Text(int there) => new Dictionary<string, int>().ContainsKey(there == 0 ? null : "a") ? 1 : 0;
                [UnmanagedCallersOnly(EntryPoint = "dequeue")] public static int Dequeue(int count) => Queued(count).Dequeue();
                [UnmanagedCallersOnly(EntryPoint = "first")] public static int First(int count) => Queued(count).Peek();
                [UnmanagedCallersOnly(EntryPoint = "pop")] public static int Pop(int count) => Stacked(count).Pop();
                [UnmanagedCallersOnly(EntryPoint = "top")] public static int Top(int count) => Stacked(count).Peek();
                [UnmanagedCallersOnly(EntryPoint = "arena")]
                public static int InAnArena(int count) { var arena = count == -2 ? default : new Arena(); return arena.Span<long>(count).Length; }
                [UnmanagedCallersOnly(EntryPoint = "character")] public static int Character(int at) => new StringBuilder("abc")[at];
                [UnmanagedCallersOnly(EntryPoint = "cut")]
                public static int Cut(int length) { var text = new StringBuilder("abc"); text.Length = length; return text.Remove(1, 2).Length; }
                [UnmanagedCallersOnly(EntryPoint = "small")]
                public static int Small(int kind)
                {
                    int size = kind < 0 ? kind / 10 : 1;
                    return (kind % 10) switch
                    {
                        0 => new Dictionary<int, int>(size).Count,
                        -1 => new HashSet<int>(size).Count,
                        -2 => new Queue<int>(size).Count,
                        _ => new Stack<int>(size).Count,
                    };
                }
                [UnmanagedCallersOnly(EntryPoint = "changed")]
                public static int Changed(int kind)
                {
                    int sum = 0;
                    var map = Two();
                    if (kind == 0) foreach (var (key, value) in map) { map[key] = 5; map.Remove(1); sum += value; }
                    if (kind == 1) foreach (int key in map.Keys) map[key + 5] = 1;
                    var set = new HashSet<int> { 1, 2 };
                    if (kind == 2) foreach (int value in set) set.Add(value + 5);
                    var queue = Queued(3);
                    if (kind == 3) foreach (int value in queue) queue.Enqueue(value);
                    var stack = Stacked(3);
                    if (kind == 4) foreach (int value in stack) stack.Pop();
                    return sum;
                }
            }
            """;
        (string Export, int Right, int[] Wrong)[] cases =
        [
            ("get", 2, [3, -1]), ("set", 2, [3, -1]), ("insert", 3, [4, -1]), ("removeAt", 2, [3, -1]), ("remove", 1, [2, 4, -1]),
            ("add", 3, [4, -1]), ("find", 3, [4, -1]), ("new", 0, [-1, int.MaxValue]), ("capacity", 3, [2, -1, int.MaxValue]),
            ("count", 5, [-1]), ("loop", 4, [5, 7]),
            ("key", 2, [3]), ("again", 3, [2]), ("text", 1, [0]), ("dequeue", 1, [0]), ("first", 1, [0]), ("pop", 1, [0]), ("top", 1, [0]),
            ("arena", 9, [-1, -2, int.MaxValue]), ("character", 2, [3, -1]), ("cut", 3, [2, -1]),
            ("small", 0, [-10, -11, -12, -13]), ("changed", 0, [1, 2, 3, 4]),
        ];
        using var assets = TestAssets.Create();
        var compiled = Compile(assets, "BarebonesFailedList", Source, optimization);

        var results = BarebonesModule.Call(compiled, assets.Directory,
            [.. cases.SelectMany(static test => test.Wrong.Prepend(test.Right).Select(value => new object[] { test.Export, value }))]).Results;

        Assert.Equal(cases.SelectMany(static test => test.Wrong.Select(value => $"{test.Export}({value}) trap").Prepend($"{test.Export}({test.Right})")),
            cases.SelectMany(static test => test.Wrong.Prepend(test.Right).Select(value => $"{test.Export}({value})"))
                .Zip(results, static (call, result) => result == "trap" ? $"{call} trap" : call));
    }

    [Theory]
    [InlineData("foreach (int value in (IEnumerable<int>)new List<int>()) sum += value;", "loop over the collection itself, or over a span")]
    [InlineData("foreach (object value in (System.Collections.IEnumerable)new List<int>()) sum++;", "loop over the collection itself, or over a span")]
    [InlineData("sum = new List<Plain>().IndexOf(default);", "boxing Plain")]
    [InlineData("sum = new HashSet<Plain>().Count + (new HashSet<Plain>().Add(default) ? 1 : 0);", "boxing Plain")]
    [InlineData("foreach (var pair in (IEnumerable<KeyValuePair<int, int>>)new Dictionary<int, int>()) sum++;", "loop over the collection itself, or over a span")]
    [InlineData("sum = new System.Text.StringBuilder().ToString().Length;", "write arena.String($\"{builder}\")")]
    [InlineData("sum = new object().ToString().Length;", "write it into an arena, arena.String($\"...\")")]
    public void WhatWouldMakeAnObjectIsAnErrorThatNamesTheOtherWay(string statement, string message)
    {
        var source = $$"""
            using System.Collections.Generic;
            public struct Plain { public int Value; }
            public static class Exports
            {
                [System.Runtime.InteropServices.UnmanagedCallersOnly(EntryPoint = "run")]
                public static int Run(int sum) { {{statement}} return sum; }
            }
            """;
        using var assets = TestAssets.Create();

        var failure = Assert.Throws<CompilerException>(() => Compile(assets, "BarebonesHiddenObject", source, FinalWasmOptimization.Oz));

        Assert.Contains(message, failure.Diagnostic.Message, StringComparison.Ordinal);
    }
}
