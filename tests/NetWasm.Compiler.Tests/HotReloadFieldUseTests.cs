// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// Edits that give a field another initial value, or are the first to use one that the objects have, need nothing the program lacks.
// The last compile serves them, and code that no edit changed sees what they do.
public sealed class HotReloadFieldUseTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadFieldUseProgram";

    public static TheoryData<string, string, string, int> Edits { get; } = new()
    {
        { "an initializer that calls", Source("class Item { public int First = 1; }", "return new Item().First;"),
            Source("class Item { public int First = Twice(4); static int Twice(int value) => value * 2; }", "return new Item().First;"), 8 },
        { "an initializer that makes an object", Source("class Item { public int[] First; }", "int[] made = new int[2]; return (new Item().First ?? made).Length;"),
            Source("class Item { public int[] First = new int[3]; }", "int[] made = new int[2]; return (new Item().First ?? made).Length;"), 3 },
        // The base constructor stores a new object in one that may have moved, or grown old, in the call before it.
        { "a call before the base constructor", Source("class Base { public int[] Held; public Base(int count) { Held = new int[count]; } } class Item : Base { public Item() : base(2) { } }", "return new Item().Held.Length;"),
            Source("class Base { public int[] Held; public Base(int count) { Held = new int[count]; } } class Item : Base { public Item() : base(Count(new int[5])) { } static int Count(int[] of) { GC.KeepAlive(new int[9]); return of.Length; } }", "return new Item().Held.Length;"), 5 },
        // The constructor stores it and nothing reads it.
        { "the first read", Source(Stored, "return new Item().First;"), Source(Stored, "return new Item().First + new Item().Second;"), 8 },
        // The unedited method reads the default, and nothing writes the field.
        { "the first write", Source(Read, "return s_item.Get();"), Source(Read, "s_item.Second = 7; return s_item.Get();"), 7 },
        { "the first write through a reference", Source(Read, "return s_item.Get();"), Source(Read, "ref int second = ref s_item.Second; second = 6; return s_item.Get();"), 6 },
        { "the first null", Source(Never, "return s_item.Length();"), Source(Never, "s_item.Text = null; return s_item.Length();"), 9 },
        { "the first write in a generic class", Source("class Box<T> { public T Held; public bool Has() => Held is not null; } class Item : Box<string> { }", "return s_item.Has() ? 1 : 2;"),
            Source("class Box<T> { public T Held; public bool Has() => Held is not null; } class Item : Box<string> { }", "s_item.Held = \"a\"; return s_item.Has() ? 1 : 2;"), 1 },
        { "a field of a generic struct", Source("struct Pair<T> { public T One; public T Other; } class Item { public Pair<string> Held; }", "s_item.Held.One = \"a\"; GC.KeepAlive(new int[2]); return s_item.Held.One.Length;"),
            Source("struct Pair<T> { public T One; public T Other; } class Item { public Pair<string> Held; }", "s_item.Held.Other = \"abc\"; GC.KeepAlive(new int[9]); return s_item.Held.Other.Length;"), 3 },
        // Written in its place, while a collection before each allocation moves or frees what no root holds.
        { "a call that has no function", Source("class Item { public int First = 1; }", "byte[] bytes = new byte[8]; bytes[1] = 1; return bytes[1];"),
            Source("class Item { public int First = 1; }", "byte[] bytes = new byte[8]; bytes[1] = 1; int read = System.Runtime.CompilerServices.Unsafe.As<byte, int>(ref bytes[0]); return new byte[4].Length + read / 256 + bytes[1];"), 6 },
    };

    private const string Stored = "class Item { public int First = 1; public int Second = 7; }";
    private const string Read = "class Item { public int Second; public int Get() => Second; }";
    private const string Never = "class Item { public string Text = \"abc\"; public int Length() { try { return Text.Length; } catch (NullReferenceException) { return 9; } } }";

    [Theory]
    [MemberData(nameof(Edits))]
    public void IsServedFromTheLastCompile(string name, string before, string after, int edited)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            var running = Compile(assets, memory, target, before);

            var edit = Compile(assets, memory, target, after);

            Assert.True(edit.PatchedLastCompile && edit.RestartReason is null, $"{name}: {edit.RestartReason ?? memory.InputReport(Program)}");
            var runs = programs.Run(assets.Directory, target, running, [edit.Patch!], 3);
            var fresh = programs.Run(assets.Directory, target, Compile(assets, new(), target, after), [], 3);
            Assert.Equal((name, edited, edited), (name, runs[^1], fresh[0]));
            Assert.NotEqual(edited, runs[0]);
        }
    }

    // No object of the class exists, so the last compile has no place for its field.
    [Theory]
    [InlineData("class None { public int Far; }", "None none = null;")]
    [InlineData("class None<T> { public T Far; }", "None<int> none = null;")]
    public void AFieldOfAClassTheProgramLacksIsCompiledWhole(string type, string none)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var running = Compile(assets, memory, WasmTarget.Wasm32, Source(type + "class Item { }", Tried("throw null;")));

        var edit = Compile(assets, memory, WasmTarget.Wasm32, Source(type + "class Item { }", Tried(none + " return none.Far;")));

        Assert.True(!edit.PatchedLastCompile && edit.RestartReason is null, edit.RestartReason ?? memory.InputReport(Program));
        Assert.Equal([4, 4], programs.Run(assets.Directory, WasmTarget.Wasm32, running, [edit.Patch!], 3));

        static string Tried(string code) => $"try {{ {code} }} catch (NullReferenceException) {{ return 4; }}";
    }

    private static string Source(string types, string edit) => $$"""
        using System;
        {{types}}
        public static class EntryPoint
        {
            private static readonly Item s_item = new();
            // As every larger program has it.
            private static readonly object s_number = 1;
            public static int Run(int value) => Edit(value) + (s_number is null ? 1000 : 0);
            private static int Edit(int value) { {{edit}} }
        }
        """;

    private ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target, string source)
    {
        var options = new CompilerOptions(assets.CompileSourceWithCompilerAndPdb(Program, source, allowUnsafe: true), [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: FinalWasmOptimization.O0)
        {
            HotReloadAssemblies = [Program],
            Collector = programs.Collector,
            IntermediateOutputPath = Program,
            CompiledUnits = true,
        };
        using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(memory).BuildServiceProvider();
        return services.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
    }
}
