// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Concurrent;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.Logging;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Which method a program's Delete names: node.Delete() and Memory.Delete(node) beside types and namespaces of the program's own
// with the same names.
public sealed class BarebonesDeleteNameCompilationTests
{
    private const string Allocator = """
        extern unsigned char __heap_base;
        int live;
        void *malloc(__SIZE_TYPE__ size) { live++; return &__heap_base + live * 256; }
        void free(void *memory) { if (memory) live--; }
        int count(void) { return live; }
        """;

    private const string Count = """
        public static class Heap { [System.Runtime.InteropServices.DllImport("counting")] public static extern int count(); }
        """;

    [Theory]
    [InlineData("""
        using NetWasm;
        using System;
        public class Node { public int Value; }
        public struct Memory<T> { public T Value; }
        public static class Entry
        {
            public static int Run(int input)
            {
                Node first = new Node(), second = new Node();
                var kept = new Memory<int> { Value = input };
                first.Delete();
                Memory.Delete(second);
                return kept.Value * 10 + Heap.count();
            }
        }
        """)]
    [InlineData("""
        using NetWasm;
        namespace Game
        {
            public class Node { public int Value; }
            public static class Memory { public static int Used() => 7; }
            public static class Entry
            {
                public static int Run(int input)
                {
                    Node node = new Node { Value = input };
                    int result = node.Value * 10;
                    node.Delete();
                    return result + (Memory.Used() == 7 ? Heap.count() : 9);
                }
            }
        }
        public static class Entry { public static int Run(int input) => Game.Entry.Run(input); }
        """)]
    [InlineData("""
        namespace NetWasm.Game
        {
            public class Node { public int Value; }
            public static class Entry
            {
                public static int Run(int input)
                {
                    Node node = new Node { Value = input };
                    Node other = new Node();
                    int result = node.Value * 10;
                    node.Delete();
                    Memory.Delete(other);
                    return result + Heap.count();
                }
            }
        }
        public static class Entry { public static int Run(int input) => NetWasm.Game.Entry.Run(input); }
        """)]
    public void DeleteFreesBesideTheProgramsOwnNames(string source)
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();

        var compiled = Compile(assets, source, logs);

        Assert.Equal("40", BarebonesModule.Run(compiled, assets.Directory, 4));
        Assert.DoesNotContain(logs.Entries, static entry => entry.Level >= LogLevel.Warning);
    }

    // C# takes an instance method before an extension method. The static form still frees.
    [Fact]
    public void AClassWithADeleteOfItsOwnWarns()
    {
        using var assets = TestAssets.Create();
        var logs = new CapturingLoggerProvider();

        var compiled = Compile(assets, """
            using NetWasm;
            public class Row { public int Value; public int Delete() => Value; }
            public class Page : Row { }
            public class Table { public int Value; public int Delete(int rows = 1) => rows; }
            public class Log { public int Value; public int Delete(string name) => 5; }
            public struct Cell { public int Delete() => 1; }
            public static class Entry
            {
                public static int Run(int input)
                {
                    Page page = new Page { Value = input };
                    Table table = new Table();
                    Log log = new Log();
                    int result = page.Delete() * 1000 + table.Delete() * 100 + Heap.count() * 10;
                    Memory.Delete(page);
                    Memory.Delete(table);
                    log.Delete();
                    return result + Heap.count() + new Cell().Delete();
                }
            }
            """, logs);

        Assert.Equal("4131", BarebonesModule.Run(compiled, assets.Directory, 4));
        var warnings = logs.Entries.Where(static entry => entry.Level >= LogLevel.Warning).ToArray();
        Assert.All(warnings, static warning => Assert.Equal("NW1033", warning.Id.Name));
        Assert.Equal(["Row::Delete", "Table::Delete"], warnings.Select(static warning => warning.Message.Split(' ')[0]));
    }

    private static CompilationResult Compile(TestAssets assets, string source, CapturingLoggerProvider logs)
    {
        var library = assets.CompileBarebonesLibrary();
        var assembly = assets.CompileSourceWithoutCoreLib("BarebonesDeleteName", source + Count + BarebonesModule.Exports, library);
        using var services = new ServiceCollection()
            .AddNetWasmCompiler()
            .AddSingleton<ILoggerProvider>(logs)
            .BuildServiceProvider();
        return NetWasmCompiler.Compile(services, new CompilerOptions(assembly, [library], "", "", [], WasmTarget.Wasm32,
            EntryPointKind: CompilerEntryPointKind.Library, Optimization: FinalWasmOptimization.Oz)
        {
            Barebones = true,
            NativeArchives = [("counting", NativeTestArchive.Build(assets.Directory, "counting.c", Allocator, WasmTarget.Wasm32, "-fno-builtin"))],
        });
    }

    private sealed class CapturingLoggerProvider : ILoggerProvider, ILogger
    {
        public ConcurrentQueue<(LogLevel Level, EventId Id, string Message)> Entries { get; } = new();

        public ILogger CreateLogger(string categoryName) => this;

        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;

        public bool IsEnabled(LogLevel logLevel) => logLevel >= LogLevel.Warning;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) => Entries.Enqueue((logLevel, eventId, formatter(state, exception)));

        public void Dispose()
        {
        }
    }
}
