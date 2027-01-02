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
    private const string Structs = " struct Large { public long A, B, C; public int Count => 0; } struct Padded { public int A; public long B; public int C; }";

    // An edit that is the first to box a type is compiled whole for that.
    private const string Boxed = "object[] boxed = [1L, new Large(), new Padded()]; return s_item.First + boxed.Length;";

    // F: served from the last compile. W: compiled whole, and patched.
    public static TheoryData<string, string[], string, int> Edits { get; } = new()
    {
        { "written and read", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Second = 7; }", "int old = s_item.Second; s_item.Second = 5; return 1000 + old * 100 + s_item.Second * 10 + new Item().Second;")], "F", 1057 },
        { "added to by reference", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public long Second; }", "ref long second = ref s_item.Second; second += 3; Twice(ref s_item.Second); return 100 + (int)second; } static void Twice(ref long value) { value *= 2;")], "W", 106 },
        { "volatile", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public volatile int Second = 7; }", "s_item.Second = 5; return 100 + s_item.Second;")], "F", 105 },
        { "between others", [Kept("class Item { public int First = 1; public string Last = \"abc\"; }", "return s_item.First;"),
            Kept("class Item { public int First = 1; public double Middle = 0.5; public string Last = \"abc\"; }", "return 100 + s_item.First * 10 + s_item.Last.Length + (int)(new Item().Middle * 2) + (int)s_item.Middle;")], "W", 114 },
        { "a reference, across collections", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int[] Second; }", "s_item.Second = Numbers(); GC.Collect(); for (int i = 0; i < 100; i++) new Item().Second = Numbers(); GC.Collect(); return 100 + s_item.Second[1]; } static int[] Numbers() { return [1, 5];")], "W", 105 },
        { "a struct", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public (int X, string Y) Second; }", "s_item.Second.X = 3; s_item.Second.Y ??= \"ab\"; s_item.Second.X++; return 100 + s_item.Second.X * 10 + s_item.Second.Y.Length;")], "F", 142 },
        { "a property's", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public string Second { get; set; } = \"abc\"; }", "return 100 + (s_item.Second is null ? 10 : 20) + new Item().Second.Length;")], "F", 113 },
        { "an event's", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public event Action Done; public void Raise() => Done?.Invoke(); }", "int count = 100; Action hear = () => count++; s_item.Done += hear; s_item.Raise(); s_item.Done -= hear; s_item.Raise(); return count;")], "W", 101 },
        { "of a base class", [Kept("class Base { public int Zero = 4; } class Item : Base { public int First = 1; }", "return s_item.First;"),
            Kept("class Base { public int Zero = 4; public int Third = 9; } class Item : Base { public int First = 1; public int Second = 7; }", "return 1000 + s_item.Third * 100 + s_item.Zero * 10 + s_item.First + new Item().Third + new Item().Second;")], "F", 1057 },
        { "of a generic class", [Kept("class Box<T> { public T First; } class Item : Box<string> { }", "return s_item.First is null ? 1 : 2;"),
            Kept("class Box<T> { public T First; public T Second; public int Third = 4; } class Item : Box<string> { }", "s_item.Second = \"ab\"; return 100 + s_item.Second.Length * 10 + s_item.Third + new Box<long> { Second = 5 }.Third + (int)new Box<long> { Second = 5 }.Second;")], "W", 129 },
        { "of a record", [Kept("record Item(int First = 1);", "return s_item.ToString().Length + (s_item == new Item() with { First = 2 } ? 1 : 2);"),
            Kept("record Item(int First = 1) { public int Second { get; init; } = 7; }", "var copy = new Item() with { First = 2 }; return 100 + s_item.Second * 100 + copy.Second * 10 + (s_item == new Item() ? 1 : 2) + s_item.ToString().Length;")], "F", 202 },
        { "not copied by MemberwiseClone", [Kept("class Item { public int First = 1; public Item Copy() => (Item)MemberwiseClone(); }", "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Second = 7; public Item Copy() => (Item)MemberwiseClone(); }", "return 100 + new Item { First = 2 }.Copy().First * 10 + new Item().Copy().Second;")], "W", 120 },
        { "of no object", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Second = 7; }", "Item none = null; try { return none.Second; } catch (NullReferenceException) { return 101; }")], "W", 101 },
        { "over later edits", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Second = 7; }", "s_item.Second = 3; return s_item.Second;"),
            Kept("class Item { public int First = 1; public int Third = 8; public int Second = 7; }", "return 1000 + s_item.Third * 100 + s_item.Second * 10 + new Item().Third;")], "FF", 1038 },
        { "taken away, and another added", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Second = 7; }", "s_item.Second = 3; return s_item.Second;"),
            Kept(Item, "return s_item.First + 1;"),
            Kept("class Item { public int First = 1; public int Third = 8; }", "return 1000 + s_item.Third * 100 + new Item().Third;")], "FFF", 1008 },
        { "taken away, and another of a reference type added", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Second = 7; }", "s_item.Second = 3; return s_item.Second;"),
            Kept(Item, "return s_item.First + 1;"),
            Kept("class Item { public int First = 1; public string Third = \"ab\"; }", "return 1000 + (s_item.Third is null ? 100 : 200) + new Item().Third.Length;")], "FFF", 1102 },
        { "named by reflection", [Kept(Item, "return typeof(Item).GetField(\"First\").Name.Length;"),
            Kept("class Item { public int First = 1; public int Second = 7; }", "return typeof(Item).GetField(\"Second\").Name.Length + 100;")], "W", 106 },
        { "moved", [Kept("class Item { public int First = 1; public string Second = \"abc\"; }", "return s_item.First;"),
            Kept("class Item { public string Second = \"abc\"; public int First = 1; }", "return 100 + s_item.First * 10 + s_item.Second.Length + new Item().First;")], "F", 114 },
        { "of a generic class that had a constructor", [Kept("class Box<T> { public T First; public int Zero = 3; } class Item : Box<string> { }", "return s_item.First is null ? 1 : 2;"),
            Kept("class Box<T> { public T First; public int Zero = 3; public T Second; public int Third = 4; } class Item : Box<string> { }", "s_item.Second = \"ab\"; return 100 + s_item.Second.Length * 10 + s_item.Third + new Item().Third;")], "F", 124 },
        { "read by a finalizer", [Kept("class Item { public int First = 1; public static int Seen; ~Item() { Seen += First; } }", "Make(); GC.Collect(); GC.WaitForPendingFinalizers(); return Item.Seen; } static void Make() { for (int i = 0; i < 50; i++) new Item(); "),
            Kept("class Item { public int First = 1; public int Second = 1000; public static int Seen; ~Item() { Seen += Second; } }", "Item.Seen = 0; Make(); GC.Collect(); GC.WaitForPendingFinalizers(); return Item.Seen >= 40000 && Item.Seen % 1000 == 0 ? 7 : Item.Seen; } static void Make() { for (int i = 0; i < 50; i++) new Item(); ")], "F", 7 },
        { "a struct of 24 bytes", [Kept(Item + Structs, Boxed),
            Kept("class Item { public int First = 1; public Large Second = new() { A = 5, C = 1L << 40 }; }" + Structs, "s_item.Second.B = 1L << 33; s_item.Second.A++; Large held = s_item.Second; held.C = 9; return 100 + (int)(s_item.Second.B >> 32) + (int)s_item.Second.A * 10 + (int)s_item.Second.C + (int)(new Item().Second.C >> 40) + new Item().Second.Count;")], "F", 113 },
        { "a struct with padding", [Kept(Item + Structs, Boxed),
            Kept("class Item { public int First = 1; public Padded Second; }" + Structs, "s_item.Second = new() { A = 200, B = 1L << 35, C = 7 }; s_item.Second.C++; Padded held = s_item.Second; return 100 + (held.A == 200 ? 10 : 0) + (int)(held.B >> 35) + held.C;")], "F", 119 },
        { "a decimal", [Kept(Item, "decimal held = value; return (int)held;"),
            Kept("class Item { public int First = 1; public decimal Second = 2.5m; }", "decimal held = value; s_item.Second = held / 2; s_item.Second += 1; return 100 + (int)(s_item.Second * 10) + (int)(new Item().Second * 2);")], "W", 130 },
        { "an enum of another assembly", [Kept(Item, "object[] held = [DayOfWeek.Friday, StringSplitOptions.None]; return s_item.First + held.Length;"),
            Kept("class Item { public int First = 1; public DayOfWeek Second = DayOfWeek.Friday; public StringSplitOptions Third; }", "s_item.Second = DayOfWeek.Monday; s_item.Third |= StringSplitOptions.TrimEntries; return 100 + (int)s_item.Second * 10 + (int)s_item.Third + (int)new Item().Second * 20;")], "F", 212 },
        { "a reference to it, held while the table grows", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Second; public string Third; }", "Item[] others = new Item[100]; ref int held = ref s_item.Second; ref string text = ref s_item.Third; for (int i = 0; i < 100; i++) { others[i] = new Item(); others[i].Second = i; others[i].Third = \"other\"; } GC.Collect(); held = 5; text = \"abc\"; others[3].Second++; GC.Collect(); return 100 + s_item.Second * 10 + s_item.Third.Length + others[3].Second;")], "W", 157 },
        { "changed by Interlocked", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Second; public long Third; }", "System.Threading.Interlocked.Increment(ref s_item.Second); System.Threading.Interlocked.Add(ref s_item.Second, 4); int old = System.Threading.Interlocked.CompareExchange(ref s_item.Second, 7, 5); System.Threading.Interlocked.Exchange(ref s_item.Third, 3L); return 100 + old * 10 + s_item.Second + (int)s_item.Third;")], "W", 160 },
        { "taken away, and added with another type", [Kept(Item, "object held = 1L; return held is long ? s_item.First : 0;"),
            Kept("class Item { public int First = 1; public int Second = 7; }", "s_item.Second = 3; return s_item.Second;"),
            Kept(Item, "return s_item.First + 1;"),
            Kept("class Item { public int First = 1; public string Second = \"ab\"; }", "s_item.First = s_item.Second is null ? new Item().Second.Length : 50; s_item.Second = \"abc\"; return 1000;"),
            Kept(Item, "return s_item.First + 1;"),
            Kept("class Item { public int First = 1; public long Second = 6; }", "return 2000 + s_item.First * 100 + (int)s_item.Second * 10 + (int)new Item().Second;")], "FFFFF", 2206 },
        { "given a larger type", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Before; public int Second; public int After; }", "s_item.Before = 4; s_item.Second = 3; s_item.After = 6; return s_item.First;"),
            Kept("class Item { public int First = 1; public int Before; public long Second; public int After; }", "ref long second = ref s_item.Second; long old = second; second = -1L; return 1000 + (int)old * 100 + s_item.Before * 10 + s_item.After + (int)s_item.Second;")], "FW", 1045 },
        { "given a struct of 24 bytes", [Kept(Item + Structs, Boxed),
            Kept("class Item { public int First = 1; public int Before; public int Second; public int After; }" + Structs, "s_item.Before = 4; s_item.Second = 3; s_item.After = 6; return s_item.First;"),
            Kept("class Item { public int First = 1; public int Before; public Large Second; public int After; }" + Structs, "ref Large second = ref s_item.Second; int old = (int)(second.A + second.B + second.C); second = new() { A = -1, B = -1, C = -1 }; return 1000 + old * 100 + s_item.Before * 10 + s_item.After + (int)s_item.Second.C;")], "FF", 1045 },
        { "given a smaller type", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Before; public long Second; public int After; }", "s_item.Before = 4; s_item.Second = -1L; s_item.After = 6; return s_item.First;"),
            Kept("class Item { public int First = 1; public int Before; public int Second; public int After; }", "ref int second = ref s_item.Second; int old = second; second = 5; return 1000 + old * 100 + s_item.Before * 10 + s_item.After + s_item.Second;")], "WF", 1051 },
        { "a number, given a reference type", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Before; public int Second; public int After; }", "s_item.Before = 4; s_item.Second = 3; s_item.After = 6; return s_item.First;"),
            Kept("class Item { public int First = 1; public int Before; public string Second; public int After; }", "ref string second = ref s_item.Second; int old = second is null ? 0 : 1; second = \"abc\"; GC.Collect(); return 1000 + old * 100 + s_item.Before * 10 + s_item.After + s_item.Second.Length;")], "FW", 1049 },
        { "a reference, given a number type", [Kept(Item, "return s_item.First;"),
            Kept("class Item { public int First = 1; public int Before; public string Second; public int After; }", "s_item.Before = 4; s_item.Second = \"abc\"; s_item.After = 6; return s_item.First;"),
            Kept("class Item { public int First = 1; public int Before; public int Second; public int After; }", "ref int second = ref s_item.Second; int old = second; second = 5; GC.Collect(); return 1000 + old * 100 + s_item.Before * 10 + s_item.After + s_item.Second;")], "FW", 1051 },
    };

    [Theory]
    [MemberData(nameof(Edits))]
    public void IsKeptBesideTheObjects(string name, string[] versions, string served, int edited)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            var running = Compile(assets, memory, target, versions[0]);
            var patches = new List<byte[]>();
            var (how, reasons) = ("", "");
            foreach (var version in versions.Skip(1))
            {
                var edit = Compile(assets, memory, target, version);
                Assert.True(edit.Patch is not null, $"{name}: {edit.RestartReason}");
                patches.Add(edit.Patch!);
                how += edit.PatchedLastCompile ? "F" : "W";
                if (!edit.PatchedLastCompile) reasons += memory.InputReport(Program);
            }

            Assert.Equal((name, edited), (name, programs.Run(assets.Directory, target, running, patches, 3)[^1]));
            Assert.True(served == how, $"{name}: {how}, {reasons}");
        }
    }

    // Nothing keeps an object for its values, even where one of them is the object, and the values go with it. An object of which
    // a field is only read has none.
    [Fact]
    public void ItsValuesGoWithTheObject()
    {
        const string Before = "class Held { public static int Gone; ~Held() { Gone++; } } class Item { public int First = 1; public static int Gone; ~Item() { Gone++; } }";
        var count = programs.GcStress ? 500 : 10000;
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        var running = Compile(assets, memory, WasmTarget.Wasm32, Kept(Before, "Held held = new(); return held is null ? 1 : 2;"));
        var edit = Compile(assets, memory, WasmTarget.Wasm32, Kept(Before.Replace("int First = 1;", "int First = 1; public Held Second; public int Third; public Item Fourth;", StringComparison.Ordinal), $$"""
            s_item.Second = new();
            Drop(); Settle();
            long before = GC.GetTotalMemory(true); int gone = Item.Gone, held = Held.Gone;
            Drop(); Settle();
            return Item.Gone - gone != {{count}} ? 1 : Held.Gone - held != {{count}} ? 2 : s_item.Second is null ? 3 : GC.GetTotalMemory(true) - before > 1000 ? 4 : Read();
        }
        static void Drop() { for (int i = 0; i < {{count}}; i++) { Item item = new(); item.Second = new(); item.Third = i; item.Fourth = item; } }
        static int Read()
        {
            Item[] items = new Item[{{count}}]; int sum = 100;
            for (int i = 0; i < items.Length; i++) items[i] = new();
            long before = GC.GetTotalMemory(true);
            for (int i = 0; i < items.Length; i++) sum += items[i].Third;
            return GC.GetTotalMemory(true) - before > 1000 ? 5 : items[0].First == 1 ? sum : 6;
        }
        static void Settle() { for (int i = 0; i < 3; i++) { GC.Collect(); GC.WaitForPendingFinalizers(); }
        """));

        Assert.True(edit.Patch is not null, edit.RestartReason);
        Assert.Equal([2, 100], programs.Run(assets.Directory, WasmTarget.Wasm32, running, [edit.Patch!], 3, collectsAtEveryAllocation: false));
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
