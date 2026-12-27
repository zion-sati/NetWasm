// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// Fields an edit adds to a class of which the running program holds an object. The values are those desktop .NET's dotnet watch
// gave: an old object has the type's default and a new one what its constructor stored. For a generic class desktop throws a
// MissingFieldException instead, and it starts again where an added field is taken away.
public sealed class HotReloadAddedFieldTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadFieldProgram";
    private const string Item = "class Item { public int First = 1; }";

    public static TheoryData<string, string[], int> Edits { get; } = new()
    {
        { "written and read", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Second = 7; }", "int old = s_item.Second; s_item.Second = 5; return 1000 + old * 100 + s_item.Second * 10 + new Item().Second;")], 1057 },
        { "added to by reference", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public long Second; }", "ref long second = ref s_item.Second; second += 3; Twice(ref s_item.Second); return 100 + (int)second; } static void Twice(ref long value) { value *= 2;")], 106 },
        { "volatile", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public volatile int Second = 7; }", "s_item.Second = 5; return 100 + s_item.Second;")], 105 },
        { "between others", [Kept("class Item { public int First = 1; public string Last = \"abc\"; }", "return s_item.First;"),
            Kept("class Item { public int First = 1; public double Middle = 0.5; public string Last = \"abc\"; }", "return 100 + s_item.First * 10 + s_item.Last.Length + (int)(new Item().Middle * 2) + (int)s_item.Middle;")], 114 },
        { "a reference, across collections", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int[] Second; }", "s_item.Second = Numbers(); GC.Collect(); for (int i = 0; i < 100; i++) new Item().Second = Numbers(); GC.Collect(); return 100 + s_item.Second[1]; } static int[] Numbers() { return [1, 5];")], 105 },
        { "a struct", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public (int X, string Y) Second; }", "s_item.Second.X = 3; s_item.Second.Y ??= \"ab\"; s_item.Second.X++; return 100 + s_item.Second.X * 10 + s_item.Second.Y.Length;")], 142 },
        { "a property's", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public string Second { get; set; } = \"abc\"; }", "return 100 + (s_item.Second is null ? 10 : 20) + new Item().Second.Length;")], 113 },
        { "an event's", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public event Action Done; public void Raise() => Done?.Invoke(); }", "int count = 100; Action hear = () => count++; s_item.Done += hear; s_item.Raise(); s_item.Done -= hear; s_item.Raise(); return count;")], 101 },
        { "of a base class", [Kept("class Base { public int Zero = 4; } class Item : Base { public int First = 1; }", "return s_item.First;"),
            Kept("class Base { public int Zero = 4; public int Third = 9; } class Item : Base { public int First = 1; public int Second = 7; }", "return 1000 + s_item.Third * 100 + s_item.Zero * 10 + s_item.First + new Item().Third + new Item().Second;")], 1057 },
        { "of a generic class", [Kept("class Box<T> { public T First; } class Item : Box<string> { }", "return s_item.First is null ? 1 : 2;"),
            Kept("class Box<T> { public T First; public T Second; public int Third = 4; } class Item : Box<string> { }", "s_item.Second = \"ab\"; return 100 + s_item.Second.Length * 10 + s_item.Third + new Box<long> { Second = 5 }.Third + (int)new Box<long> { Second = 5 }.Second;")], 129 },
        { "of a record", [Kept("record Item(int First = 1);", "return s_item.ToString().Length + (s_item == new Item() with { First = 2 } ? 1 : 2);"),
            Kept("record Item(int First = 1) { public int Second { get; init; } = 7; }", "var copy = new Item() with { First = 2 }; return 100 + s_item.Second * 100 + copy.Second * 10 + (s_item == new Item() ? 1 : 2) + s_item.ToString().Length;")], 202 },
        { "not copied by MemberwiseClone", [Kept("class Item { public int First = 1; public Item Copy() => (Item)MemberwiseClone(); }", "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Second = 7; public Item Copy() => (Item)MemberwiseClone(); }", "return 100 + new Item { First = 2 }.Copy().First * 10 + new Item().Copy().Second;")], 120 },
        { "of no object", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Second = 7; }", "Item none = null; try { return none.Second; } catch (NullReferenceException) { return 101; }")], 101 },
        { "over later edits", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Second = 7; }", "s_item.Second = 3; return s_item.Second;"),
            Kept("class Item { public int First = 1; public int Third = 8; public int Second = 7; }", "return 1000 + s_item.Third * 100 + s_item.Second * 10 + new Item().Third;")], 1038 },
        { "taken away, and another added", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Second = 7; }", "s_item.Second = 3; return s_item.Second;"),
            Kept(Item, "return s_item.First + 1;"),
            Kept("class Item { public int First = 1; public int Third = 8; }", "return 1000 + s_item.Third * 100 + new Item().Third;")], 1008 },
        { "taken away, and another of a reference type added", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Second = 7; }", "s_item.Second = 3; return s_item.Second;"),
            Kept(Item, "return s_item.First + 1;"),
            Kept("class Item { public int First = 1; public string Third = \"ab\"; }", "return 1000 + (s_item.Third is null ? 100 : 200) + new Item().Third.Length;")], 1102 },
        { "named by reflection", [Kept(Item, "return typeof(Item).GetField(\"First\").Name.Length;"),
            Kept("class Item { public int First = 1; public int Second = 7; }", "return typeof(Item).GetField(\"Second\").Name.Length + 100;")], 106 },
        { "moved", [Kept("class Item { public int First = 1; public string Second = \"abc\"; }", "return s_item.First;"),
            Kept("class Item { public string Second = \"abc\"; public int First = 1; }", "return 100 + s_item.First * 10 + s_item.Second.Length + new Item().First;")], 114 },
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void IsKeptBesideTheObjects(string name, string[] versions, int edited)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            var running = Compile(assets, memory, target, versions[0]);
            var patches = new List<byte[]>();
            foreach (var version in versions.Skip(1))
            {
                var edit = Compile(assets, memory, target, version);
                Assert.True(edit.Patch is not null, $"{name}: {edit.RestartReason}");
                patches.Add(edit.Patch!);
            }

            Assert.Equal(edited, programs.Run(assets.Directory, target, running, patches, 3)[^1]);
        }
    }

    [Theory]
    [InlineData("struct Part { public int A; }", "struct Part { public int A; public int B; }")]
    [InlineData("unsafe class Part { public int A; }", "unsafe class Part { public int A; public int* B; }")]
    [InlineData("[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] class Part { public int A; }",
        "[System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)] class Part { public int A; public int B; }")]
    public void StartsAgainWhereAnObjectCannotHaveItBeside(string before, string after)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        Compile(assets, memory, WasmTarget.Wasm32, Kept(Item + before, "return new Part().A;"));

        var edit = Compile(assets, memory, WasmTarget.Wasm32, Kept(Item + after, "return new Part().A;"));

        Assert.Null(edit.Patch);
        Assert.Contains("changed a type or member it had", edit.RestartReason, StringComparison.Ordinal);
    }

    // Methods compiled for the field beside the object are compiled again once it is in the object.
    [Fact]
    public void IsInTheObjectsOfAProgramThatStartsAgain()
    {
        const string Two = "class Item { public int First = 1; public int Second = 7; public int Sum() => First * 10 + Second; }";
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        Compile(assets, memory, WasmTarget.Wasm32, Kept(Item + "struct Part { public int A; }", "return s_item.First + new Part().A;"));
        var added = Compile(assets, memory, WasmTarget.Wasm32, Kept(Two + "struct Part { public int A; }", "return s_item.Sum() + new Part().A;"));
        Assert.True(added.Patch is not null, added.RestartReason);

        var again = Compile(assets, memory, WasmTarget.Wasm32, Kept(Two + "struct Part { public int A; public int B; }", "return s_item.Sum() + new Part().A;"));

        Assert.Null(again.Patch);
        Assert.Equal([17], programs.Run(assets.Directory, WasmTarget.Wasm32, again, [], 3));
        Assert.Equal([17], programs.Run(assets.Directory, WasmTarget.Wasm32,
            Compile(assets, new UnitStoreMemory(), WasmTarget.Wasm32, Kept(Two + "struct Part { public int A; public int B; }", "return s_item.Sum() + new Part().A;")), [], 3));
    }

    private static string Kept(string types, string edit) => $$"""
        using System;
        {{types}}
        public static class EntryPoint
        {
            private static readonly Item s_item = new();
            public static int Run(int value) => Edit(value);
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
