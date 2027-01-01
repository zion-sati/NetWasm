// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// Virtual methods that an edit adds to a class or takes away while the running program holds an object of it. The object answers as
// one of a program that starts with the edit. Desktop .NET's dotnet watch starts the program again for each of them.
public sealed class HotReloadOverrideTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadOverrideProgram";
    private const string Shape = "class Shape { public virtual int Area() => 1; public virtual string Name => \"shape\"; } ";
    private const string Asks = "Shape shape = s_item; return shape.Area() * 10 + new Item().Area();";

    // F: served from the last compile. W: compiled whole, and patched.
    public static TheoryData<string, string[], string, int> Edits { get; } = new()
    {
        { "of a class of the app", [Kept(Shape + "class Item : Shape { }", Asks), Kept(Shape + "class Item : Shape { public override int Area() => 5; }", Asks)], "F", 55 },
        { "sealed", [Kept(Shape + "class Item : Shape { }", Asks), Kept(Shape + "class Item : Shape { public sealed override int Area() => 5; }", Asks)], "F", 55 },
        { "a property's", [Kept(Shape + "class Item : Shape { }", "Shape shape = s_item; return shape.Name.Length;"),
            Kept(Shape + "class Item : Shape { public override string Name => \"ab\"; }", "Shape shape = s_item; return shape.Name.Length * 10 + new Item().Name.Length;")], "F", 22 },
        { "that calls its base", [Kept(Shape + "class Item : Shape { }", Asks), Kept(Shape + "class Item : Shape { public override int Area() => base.Area() + 4; }", Asks)], "F", 55 },
        { "ToString", [Kept("class Item { }", "object item = s_item; return item.ToString().Length + $\"{s_item}\".Length + Text(s_item).Length; } static string Text<T>(T item) { return item.ToString();"),
            Kept("class Item { public override string ToString() => \"abc\"; }", "object item = s_item; return item.ToString().Length + $\"{s_item}\".Length * 10 + Text(s_item).Length * 100 + string.Concat(s_item, new Item()).Length * 1000; } static string Text<T>(T item) { return item.ToString();")], "F", 6333 },
        { "ToString of a sealed class", [Kept("sealed class Item { }", "object item = s_item; return item.ToString().Length + $\"{s_item}\".Length + Text(s_item).Length; } static string Text<T>(T item) { return item.ToString();"),
            Kept("sealed class Item { public override string ToString() => \"abc\"; }", "object item = s_item; return item.ToString().Length + $\"{s_item}\".Length * 10 + Text(s_item).Length * 100; } static string Text<T>(T item) { return item.ToString();")], "W", 333 },
        { "of a sealed class, called by code that stays", [Kept(Shape + "sealed class Item : Shape { }", "Shape shape = s_item; return shape.Area() * 100 + s_item.Area() * 10 + new Item().Area();"),
            Kept(Shape + "sealed class Item : Shape { public override int Area() => 5; }", "Shape shape = s_item; return shape.Area() * 100 + s_item.Area() * 10 + new Item().Area();")], "F", 555 },
        { "ToString, called by code that stays", [Kept("class Item { }", Texts), Kept("class Item { public override string ToString() => \"abc\"; }", Texts)], "F", 3333 },
        { "through a delegate that code makes at each call", [Kept(Shape + "class Item : Shape { }", "Shape shape = s_item; Func<int> area = shape.Area; return area();"),
            Kept(Shape + "class Item : Shape { public override int Area() => 5; }", "Shape shape = s_item; Func<int> area = shape.Area; return area();")], "F", 5 },
        { "of a generic method", [Kept("class Shape { public virtual int Side<T>(T value) => 1; } class Item : Shape { }", "Shape shape = s_item; return shape.Side(7) * 10 + shape.Side(\"a\");"),
            Kept("class Shape { public virtual int Side<T>(T value) => 1; } class Item : Shape { public override int Side<T>(T value) => typeof(T) == typeof(int) ? 5 : 6; }", "Shape shape = s_item; return shape.Side(7) * 10 + shape.Side(\"a\");")], "F", 56 },
        { "Equals and GetHashCode", [Kept("class Item { }", Alike), Kept("class Item { public override bool Equals(object other) => other is Item; public override int GetHashCode() => 7; }", Alike)], "F", 1111 },
        { "of a class of the library", [Kept("class Item : Exception { }", Said),
            Kept("class Item : Exception { public override string Message => \"abc\"; }", Said)], "F", 31 },
        { "in a base class", [Kept(Shape + "class Middle : Shape { } class Own : Middle { public override int Area() => 7; } class Item : Middle { }", "Shape shape = s_item, own = new Own(), middle = new Middle(); return shape.Area() * 100 + own.Area() * 10 + middle.Area();"),
            Kept(Shape + "class Middle : Shape { public override int Area() => 5; } class Own : Middle { public override int Area() => 7; } class Item : Middle { }", "Shape shape = s_item, own = new Own(), middle = new Middle(); return shape.Area() * 100 + own.Area() * 10 + middle.Area();")], "F", 575 },
        { "in a generic class", [Kept(Shape + "class Box<T> : Shape { } class Item : Box<string> { }", "Shape shape = s_item, other = new Box<long>(); return shape.Area() * 10 + other.Area();"),
            Kept(Shape + "class Box<T> : Shape { public override int Area() => typeof(T) == typeof(string) ? 5 : 6; } class Item : Box<string> { }", "Shape shape = s_item, other = new Box<long>(); return shape.Area() * 10 + other.Area();")], "F", 56 },
        { "through an interface", [Kept("interface IArea { int Area(); } class Shape : IArea { public virtual int Area() => 1; } class Item : Shape { }", "IArea shape = s_item; return shape.Area();"),
            Kept("interface IArea { int Area(); } class Shape : IArea { public virtual int Area() => 1; } class Item : Shape { public override int Area() => 5; }", "IArea shape = s_item; return shape.Area() * 10 + ((IArea)new Item()).Area();")], "F", 55 },
        { "instead of an interface's own", [Kept("interface INamed { string Name => \"shape\"; } class Item : INamed { }", "INamed item = s_item; return item.Name.Length;"),
            Kept("interface INamed { string Name => \"shape\"; } class Item : INamed { public virtual string Name => \"ab\"; }", "INamed item = s_item; return item.Name.Length;")], "F", 2 },
        { "with a class that has one too", [Kept(Shape + "class Item : Shape { }", Asks),
            Kept(Shape + "class Item : Shape { public override int Area() => 5; } class Added : Item { public override int Area() => 7; }", "Shape shape = s_item, added = new Added(); return shape.Area() * 10 + added.Area();")], "F", 57 },
        { "with a static field that has a value", [Kept(Shape + "class Item : Shape { }", Asks),
            Kept(Shape + "class Item : Shape { static int s_side = 5; public override int Area() => s_side; }", Asks)], "F", 55 },
        { "with an iterator", [Kept(Sums + "class Item : Shape { }", Totals),
            Kept(Sums + "class Item : Shape { static IEnumerable<int> Sides() { yield return 2; yield return 3; } public override int Area() => Sum(Sides()); }", Totals)], "F", 155 },
        { "with an iterator of the object", [Kept(Sums + "class Item : Shape { }", Totals),
            Kept(Sums + "class Item : Shape { IEnumerable<int> Sides() { yield return base.Area(); yield return 4; } public override int Area() => Sum(Sides()); }", Totals)], "F", 155 },
        { "with a static field that has a value and an iterator, one after another", [Kept(Sums + "class Item : Shape { }", Totals),
            Kept(Sums + "class Item : Shape { static int s_side = 2; static IEnumerable<int> Sides() { yield return s_side; yield return 3; } public override int Area() => Sum(Sides()); }", Totals),
            Kept(Sums + "class Item : Shape { static int s_side = 2; static IEnumerable<int> Sides() { yield return s_side; yield return 4; } public override int Area() => Sum(Sides()) + 1; }", Totals)], "FF", 177 },
        // What a delegate calls is settled when it is made, as on desktop.
        { "through delegates", [Kept(Shape + "class Item : Shape { } static class Held { public static Func<int> Area; }", "Held.Area ??= ((Shape)s_item).Area; return Held.Area() + new Shape().Area();"),
            Kept(Shape + "class Item : Shape { public override int Area() => 5; } static class Held { public static Func<int> Area; }", "Held.Area ??= new Shape().Area; Func<int> area = ((Shape)s_item).Area; return Held.Area() * 10 + area();")], "F", 15 },
        { "by the library's code", [Kept("class Item { }", Contained),
            Kept("class Item { public override bool Equals(object other) => other is Item; public override int GetHashCode() => 7; }", Contained)], "F", 11 },
        { "one after another", [Kept(Shape + "class Item : Shape { }", Asks), Kept(Shape + "class Item : Shape { public override int Area() => 5; }", Asks),
            Kept(Shape + "class Item : Shape { public override int Area() => 6; public override string Name => \"ab\"; }", "Shape shape = s_item; return shape.Area() * 10 + shape.Name.Length;")], "FF", 62 },
        { "taken away", [Kept(Shape + "class Item : Shape { public override int Area() => 5; }", Asks), Kept(Shape + "class Item : Shape { }", Asks)], "F", 11 },
        { "taken away and back", [Kept(Shape + "class Item : Shape { }", Asks), Kept(Shape + "class Item : Shape { public override int Area() => 5; }", Asks),
            Kept(Shape + "class Item : Shape { }", Asks), Kept(Shape + "class Item : Shape { public override int Area() => 8; }", Asks)], "FFF", 88 },
        { "a new virtual method, taken away and back", [Kept(Shape + "class Item : Shape { }", Both), Side("Side() => 3", "Side() => 4", "shape.Side() * 10 + new Shape().Side()"), Kept(Shape + "class Item : Shape { }", Asks),
            Side("Side() => 6", "Side() => 7", "shape.Side() * 10 + new Shape().Side()")], "FFF", 76 },
        { "a new virtual method", [Kept(Shape + "class Item : Shape { }", Both), Kept(Shape.Replace("Area", "Side() => 3; public virtual int Area", StringComparison.Ordinal) + "class Item : Shape { public override int Side() => 4; }", "Shape shape = s_item; return shape.Side() * 10 + new Shape().Side();")], "F", 43 },
        { "a new abstract method", [Kept("abstract class Shape { public int First = 1; } class Item : Shape { }", "Shape shape = s_item; return shape.First;"),
            Kept("abstract class Shape { public int First = 1; public abstract int Side(); } class Item : Shape { public override int Side() => 4; }", "Shape shape = s_item; return shape.Side() * 10 + shape.First;")], "F", 41 },
        { "that hides one", [Kept(Shape + "class Item : Shape { }", Asks), Kept(Shape + "class Item : Shape { public new virtual int Area() => 5; }", Asks)], "F", 15 },
    };

    private static string Side(string first, string own, string asks) =>
        Kept(Shape.Replace("Area", $"{first}; public virtual int Area", StringComparison.Ordinal) + $"class Item : Shape {{ public override int {own}; }}", $"Shape shape = s_item; return {asks};");

    private const string Sums = "class Shape { public virtual int Area() => 1; static IEnumerable<int> Known() { yield return 1; } public static int Used() => Sum(Known()); " +
        "public static int Sum(IEnumerable<int> items) { var sum = 0; foreach (var item in items) sum += item; return sum; } } ";
    private const string Totals = "Shape shape = s_item; return shape.Area() * 10 + new Item().Area() + Shape.Used() * 100;";
    private const string Both = "Shape shape = s_item; return shape.Area() * 10 + new Shape().Area();";
    private const string Said = "Exception item = s_item; return item.Message.Length * 10 + (item.ToString().Contains(\"abc\") ? 1 : 0);";
    private const string Contained = "var list = new System.Collections.Generic.List<object> { s_item }; return (list.Contains(new Item()) ? 1 : 2) * 10 + new System.Collections.Generic.HashSet<object> { s_item, new Item() }.Count;";
    private const string Texts = "object item = s_item; return item.ToString().Length + s_item.ToString().Length * 10 + $\"{s_item}\".Length * 100 + string.Concat(s_item, \"\").Length * 1000;";

    private const string Alike = "object item = s_item, other = new Item(); var known = new System.Collections.Generic.Dictionary<object, int> { [s_item] = 1 }; return (item.Equals(other) ? 1 : 2) + (known.ContainsKey(other) ? 10 : 20) + (Equals(s_item, other) ? 100 : 200) + (item.GetHashCode() == other.GetHashCode() ? 1000 : 2000);";

    [Theory]
    [MemberData(nameof(Edits))]
    public void AnswersForTheObjectsThatAreThere(string name, string[] versions, string served, int edited)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            var running = Compile(assets, memory, target, versions[0]);
            var patches = new List<byte[]>();
            var how = "";
            foreach (var version in versions.Skip(1))
            {
                var edit = Compile(assets, memory, target, version);
                Assert.True(edit.Patch is not null, $"{name}: {edit.RestartReason}");
                patches.Add(edit.Patch!);
                how += edit.PatchedLastCompile ? "F" : "W";
            }

            Assert.Equal((name, edited), (name, programs.Run(assets.Directory, target, running, patches, 3)[^1]));
            Assert.True(served == how, $"{name}: {how}, {memory.InputReport(Program)}");
            using var fresh = TestAssets.Create();
            Assert.Equal((name, edited), (name, Assert.Single(programs.Run(fresh.Directory, target, Compile(fresh, new UnitStoreMemory(), target, versions[^1]), [], 3))));
        }
    }

    // A struct's callers know what answers, no object is registered for a new finalizer, an interface's own method may have no answer, and
    // a method that answers under another name is listed with its type. What a type or method is declared as stays, with a body changed or none.
    [Theory]
    [InlineData("struct Part { public int A; }", "struct Part { public int A; public override string ToString() => \"abc\"; }")]
    [InlineData("class Part { public int A; }", "class Part { public int A; ~Part() { A = 1; } }")]
    [InlineData("class Part { public int A; ~Part() { A = 1; } }", "class Part { public int A; }")]
    [InlineData("interface IPart { int B(); } class Part : IPart { public int A; public int B() => 1; }", "interface IPart { int B(); int C() => 2; } class Part : IPart { public int A; public int B() => 1; }")]
    [InlineData("interface IPart { int B() => 1; } class Part : IPart { public int A; }", "interface IPart { int B() => 1; } class Part : IPart { public int A; int IPart.B() => 2; }")]
    [InlineData("interface IPart { } class Shape { } class Part : Shape { public int A; }", "interface IPart { } class Shape : IPart { } class Part : Shape { public int A; }")]
    [InlineData("interface IPart { } interface IShape { } class Part : IShape { public int A; }", "interface IPart { } interface IShape : IPart { } class Part : IShape { public int A; }")]
    [InlineData("class Part { public int A; }", "sealed class Part { public int A; }")]
    [InlineData("class Shape { public virtual int B() => 1; } class Part : Shape { public int A; public override int B() => 2; }", "class Shape { public virtual int B() => 1; } class Part : Shape { public int A; public sealed override int B() => 2; }")]
    [InlineData("class Part { public int A; public int B() => 1; }", "class Part { public int A; public virtual int B() => 1; }")]
    [InlineData("class Shape { public virtual int B() => 1; } class Part : Shape { public int A; public override int B() => 2; }", "class Shape { public int B() => 1; } class Part : Shape { public int A; public new int B() => 2; }")]
    public void StartsAgainWhereAnObjectCannotAnswer(string before, string after)
    {
        using var assets = TestAssets.Create();
        var memory = new UnitStoreMemory();
        Compile(assets, memory, WasmTarget.Wasm32, Kept("class Item { }" + before, "return new Part().A;"));

        var edit = Compile(assets, memory, WasmTarget.Wasm32, Kept("class Item { }" + after, "return new Part().A;"));

        Assert.Null(edit.Patch);
        Assert.Contains("changed a type or member it had", edit.RestartReason, StringComparison.Ordinal);
    }

    private static string Kept(string types, string edit) => $$"""
        using System;
        using System.Collections.Generic;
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
