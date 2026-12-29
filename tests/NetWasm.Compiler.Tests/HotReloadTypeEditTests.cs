// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// What an edit of a declaration does to a running program that holds an object, a delegate and a constant of the old one.
// The values are those desktop .NET's dotnet watch gave for the edits it applies. Desktop starts again for a new enum
// member, which this one takes. A delegate made before its
// lambda captured something else runs the code it was made for.
public sealed class HotReloadTypeEditTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadProgram";
    private const string Item = "class Item { public int First = 1; }";
    private const string TwoFields = "class Item { public int First = 1; public int Second = 2; }";

    private const string Up = " class Up : System.Collections.Generic.IComparer<int> { public int Compare(int a, int b) => a.CompareTo(b); }";

    // A null value: the app starts again, with the reason.
    public static TheoryData<string, string, string, int?> Edits { get; } = new()
    {
        { "instance field added", Class(Item), Class(TwoFields, "return s_item.First + new Item().Second + 100;"), 103 },
        { "instance field removed", Class(TwoFields), Class(Item, "return 101;"), null },
        { "instance field retyped", Class(Item), Class("class Item { public long First = 1; }", "return (int)s_item.First + 100;"), null },
        { "instance fields reordered", Class(TwoFields), Class("class Item { public int Second = 2; public int First = 1; }", "return s_item.First + 100;"), 101 },
        { "interface added", Class(Item), Class("class Item : IDisposable { public int First = 1; public void Dispose() { } }", "return s_item is IDisposable ? 101 : 102;"), null },
        { "base type changed", Class(Item + " class Base { }"), Class("class Item : Base { public int First = 1; } class Base { }", "return ((object)s_item) is Base ? 101 : 102;"), null },
        { "virtual method added", Class(Item), Class("class Item { public int First = 1; public virtual int Get() => 1; }", "return s_item.Get() + 100;"), null },
        { "override added", Class(Item), Class("class Item { public int First = 1; public override string ToString() => \"text\"; }", "return s_item.ToString().Length + 100;"), null },
        // CoreLib's sort makes a delegate of the comparer's method.
        { "comparer added", Class(Item + Up, Sorted("Up")), Class(Item + Up + Up.Replace("Up", "Down", StringComparison.Ordinal).Replace("a.C", "-a.C", StringComparison.Ordinal), Sorted("Down")), 3 },
        { "enum member added", Class(Item + " enum Kind { A }", "return Kind.A.ToString().Length;"), Class(Item + " enum Kind { A, Blue }", "return Kind.Blue.ToString().Length + 100;"), 104 },
        { "class removed", Class(Item + " class Gone { }", "return new Gone() is null ? 1 : 2;"), Class(Item, "return 101;"), null },
        { "method removed", Class(Item, "return Gone(); } static int Gone() { return 1;"), Class(Item, "return 101;"), 101 },
        { "method signature changed", Class(Item, "return Other(1); } static int Other(int x) { return x;"), Class(Item, "return Other(1) + 100; } static int Other(long x) { return (int)x;"), 101 },
        { "constant changed", Class(Item, "return Size; } const int Size = 1; static void None() {"), Class(Item, "return Size; } const int Size = 101; static void None() {"), null },
        { "field initializer changed", Class(Item), Class("class Item { public int First = 5; }", "return s_item.First * 10 + new Item().First + 100;"), 115 },
        { "lambda changed", Class(Item, "s_kept ??= () => 1; return s_kept();"), Class(Item, "s_kept ??= () => 101; return s_kept() + 200;"), 301 },
        { "lambda captures less", Class(Item, "int a = 1, b = 2; s_kept ??= () => a + b; return s_kept();"), Class(Item, "int a = 1, b = 2; Func<int> now = () => b; return s_kept() * 10 + now() + 100;"), 132 },
        { "local function captures where a lambda did", Class(Item, "int a = 1; s_kept ??= () => a; return s_kept();"), Class(Item, "int a = 100; int Now() => a + 1; return s_kept() * 1000 + Now();"), 1101 },
        { "lambda captures more", Class(Item, "int a = 1, b = 2; s_kept ??= () => a; return s_kept() + b;"), Class(Item, "int a = 1, b = 2; s_kept ??= () => a + b; return s_kept() + 100;"), 101 },
    };

    // What the program wrote and what waits in it, with the edit taking the code away that wrote it or changing the code that waits.
    public static TheoryData<string, string, string, int?> Lasting { get; } = new()
    {
        { "last store of a static field removed", Lasts("", "s_kept ??= [7]; return s_kept[0];"), Lasts(Added, "return s_kept is null ? 1 : new Added().Hundred + s_kept[0];"), 107 },
        { "last store of an instance field removed", Lasts(Holder, "s_holder.Value = 7; return s_holder.Get();"), Lasts(Holder + Added, "return new Added().Hundred + s_holder.Get();"), 107 },
        { "last allocation of an override's type removed", Lasts(Shapes, "s_shape ??= new Circle(); return s_shape.Area();"), Lasts(Shapes + Added, "return new Added().Hundred + s_shape.Area();"), 107 },
        { "last allocation of an implementation's type removed", Lasts(Shapes, "s_shape ??= new Circle(); return ((INamed)s_shape).Name.Length;"), Lasts(Shapes + Added, "return new Added().Hundred + ((INamed)s_shape).Name.Length;"), 106 },
        { "last allocation of a tested type removed", Lasts(Shapes, "s_shape ??= new Circle(); return s_shape.Area();"), Lasts(Shapes + Added, "return new Added().Hundred + (s_shape is Circle ? 1 : 2);"), 101 },
        { "last allocation of a compared type removed", Lasts(Shapes, "s_shape ??= new Circle(); return s_shape.Area();"), Lasts(Shapes + Added, "return new Added().Hundred + (s_shape.GetType() == typeof(Circle) ? 1 : 2);"), 101 },
        { "last type object of a type removed", Lasts(Shapes + " static Type s_type;", "s_type ??= typeof(Circle); return s_type.Name.Length;"), Lasts(Shapes + Added + " static Type s_type;", "return new Added().Hundred + s_type.Name.Length + (s_type == typeof(Circle) ? 10 : 20);"), 116 },
        { "first type object of a native integer", Lasts("static int Which(Type type) => type == typeof(nint) ? 7 : 1;", "return Which(typeof(string));"), Lasts("static int Which(Type type) => type == typeof(nint) ? 7 : 1;" + Added, "return new Added().Hundred + Which(typeof(nint));"), 107 },
        { "first box of a native integer", Lasts("static int Which(Type type) => type == typeof(nint) ? 7 : 1;", "return Which(typeof(string));"), Lasts("static int Which(Type type) => type == typeof(nint) ? 7 : 1;" + Added, "object box = (nint)value; return new Added().Hundred + Which(box.GetType());"), 107 },
        { "last type object of a native integer removed", Lasts("static Type s_type; static int Which(Type type) => type == typeof(nint) ? 7 : 1;", "s_type ??= typeof(nint); return Which(s_type);"), Lasts("static Type s_type; static int Which(Type type) => type == typeof(nint) ? 7 : 1;" + Added, "return new Added().Hundred + Which(s_type);"), 107 },
        { "last box of a struct removed", Lasts(Boxed, "s_box ??= new Size { Side = 7 }; return s_box.ToString().Length;"), Lasts(Boxed + Added, "return new Added().Hundred + s_box.ToString().Length + (s_box.Equals(s_box) ? 10 : 20) + (s_box is Size size ? size.Side : 0);"), 121 },
        { "last box of an enum removed", Lasts("enum Kind { None, Green } static object s_box;", "s_box ??= Kind.Green; return s_box.ToString().Length;"), Lasts("enum Kind { None, Green } static object s_box;" + Added, "return new Added().Hundred + s_box.ToString().Length;"), 105 },
        { "last allocation of an exception's type removed", Lasts(Failure, "s_failure ??= new Failed(); return s_failure.Code;"), Lasts(Failure + Added, "try { throw s_failure; } catch (Failed failure) { return new Added().Hundred + failure.Code; } catch (Exception) { return 1; }"), 107 },
        { "last allocation of an array's element type removed", Lasts(Shapes + " static Shape[] s_shapes;", "s_shapes ??= new Circle[2]; s_shape = new Circle(); return s_shapes.Length;"), Lasts(Shapes + Added + " static Shape[] s_shapes;", "s_shapes[0] = s_shape; try { s_shapes[1] = new Shape(); return 1; } catch (ArrayTypeMismatchException) { return new Added().Hundred + s_shapes[0].Area(); }"), 107 },
        { "last delegate to a method removed", Lasts("static Func<int, int> s_call; static int Twice(int value) => value * 2;", "s_call ??= Twice; return s_call(4);"), Lasts("static Func<int, int> s_call; static int Twice(int value) => value * 2;" + Added, "return new Added().Hundred + s_call(4);"), 108 },
        { "lambda whose delegate is kept removed", Lasts(Call, "s_call ??= x => x * 2; return s_call(4);"), Lasts(Call + Added, "return new Added().Hundred + s_call(4);"), 108 },
        { "capturing lambda whose delegate is kept removed", Lasts(Call, "int a = 2; s_call ??= x => x * a; return s_call(4);"), Lasts(Call + Added, "return new Added().Hundred + s_call(4);"), 108 },
        { "local function whose delegate is kept removed", Lasts(Call, "s_call ??= Twice; return s_call(4); static int Twice(int x) => x * 2;"), Lasts(Call + Added, "return new Added().Hundred + s_call(4);"), 108 },
        { "lambda in a kept list of delegates removed", Lasts(Call, "s_call ??= x => { s_kept = [x]; return 1; }; return s_call(4);"), Lasts(Call + Added, "Func<int, int> more = Hundred; s_call += more; return s_call(5) + s_kept[0]; } static int Hundred(int x) { return new Added().Hundred;"), 105 },
        { "lambda that returns a struct removed", Lasts("static Func<long, (long, int, string)> s_pair;", "s_pair ??= x => (x, 2, \"abc\"); return (int)s_pair(4).Item1;"), Lasts("static Func<long, (long, int, string)> s_pair;" + Added, "var pair = s_pair(4); return new Added().Hundred + (int)pair.Item1 * 10 + pair.Item2 + pair.Item3.Length;"), 145 },
        { "iterator that is kept removed", Lasts("static IEnumerable<int> Items() { yield return 1; yield return 2; }", First), Lasts(Added, "return new Added().Hundred + (s_items.MoveNext() ? s_items.Current : 0);"), null },
        { "anonymous type of a kept object removed", Lasts("static object s_object;", "s_object ??= new { First = 1 }; return s_object.ToString().Length;"), Lasts("static object s_object;" + Added, "return new Added().Hundred + s_object.ToString().Length;"), null },
        { "method that only threw returns", Lasts("static int Soon() => throw new NotImplementedException();", Try), Lasts("static int Soon() => 107;", Try), 107 },
        { "method that only threw returns, in a full compile", Lasts("static int Soon() => throw new NotImplementedException();", Try), Lasts("static int Soon() => new Added().Hundred + 7;" + Added, Try), 107 },
        { "method that returned one string returns another", Lasts("static string Name() => \"one\";", "return Name().Length;"), Lasts("static string Name() => \"other\";", "return Name().Length;"), 5 },
        { "method that returned one string computes it", Lasts("static string Name() => \"one\";", "return Name().Length;"), Lasts("static string Name() => s_kept is null ? \"another\" : \"one\";", "return Name().Length;"), 7 },
        { "constructor that did nothing keeps a value", Lasts("sealed class Kept { public int Value; public Kept() { } }", "return new Kept().Value;"), Lasts("sealed class Kept { public int Value; public Kept() { Value = 107; } }", "return new Kept().Value;"), 107 },
        { "waiting async method changed", Lasts(Work("int got = await gate; return a + got;"), Start), Lasts(Work("int got = await gate; return a + got + 100;"), Finish), 106106 },
        { "waiting async method awaits more", Lasts(Work("int got = await gate; return a + got;"), Start), Lasts(Work("a += await Task.FromResult(1000); int got = await gate; return a + got;"), Finish), null },
        { "waiting iterator keeps another local", Lasts("static IEnumerable<int> Items() { int a = 1; yield return a; yield return a + 1; }", First), Lasts("static IEnumerable<int> Items() { int a = 1; int b = 20; yield return a + b; yield return a + b + 100; }", Second), 101 },
        { "waiting iterator keeps another local first", Lasts("static IEnumerable<int> Items() { int a = 1; yield return a; yield return a + 1; }", First), Lasts("static IEnumerable<int> Items() { int b = 20; int a = 1; yield return a + b; yield return a + b + 100; }", Second), null },
        { "waiting iterator changed", Lasts("static IEnumerable<int> Items() { yield return 1; yield return 2; }", First), Lasts("static IEnumerable<int> Items() { yield return 1; yield return 102; }", Second), 102 },
    };

    private const string Call = "static Func<int, int> s_call;";
    private const string Holder = "sealed class Holder { public int Value; public int Get() => Value; } static readonly Holder s_holder = new();";
    private const string Shapes = "interface INamed { string Name { get; } } class Shape { public virtual int Area() => 1; } sealed class Circle : Shape, INamed { public override int Area() => 7; public string Name => \"circle\"; } static Shape s_shape;";
    private const string Boxed = "struct Size { public int Side; public override string ToString() => \"size\"; } static object s_box;";
    private const string Failure = "sealed class Failed : Exception { public int Code => 7; } static Failed s_failure;";
    // Only an ordinary compile serves an edit that adds a type.
    private const string Added = " sealed class Added { public int Hundred => 100; }";
    private const string Try = "try { return Soon(); } catch (NotImplementedException) { return 1; }";
    private const string Start = "s_task ??= Work(s_gate.Task); return s_task.IsCompleted ? 1 : 2;";
    private const string Finish = "s_gate.TrySetResult(5); return s_task.Result * 1000 + Work(s_gate.Task).Result;";
    private const string First = "if (s_items is null) { s_items = Items().GetEnumerator(); s_items.MoveNext(); } return s_items.Current;";
    private const string Second = "return s_items.MoveNext() ? s_items.Current : 0;";

    private static string Work(string body) => $"static async Task<int> Work(Task<int> gate) {{ int a = 1; {body} }}";

    private static string Lasts(string members, string edit) => $$"""
        using System;
        using System.Collections.Generic;
        using System.Threading.Tasks;
        public static class EntryPoint
        {
            private static int[] s_kept;
            private static Task<int> s_task;
            private static readonly TaskCompletionSource<int> s_gate = new();
            private static IEnumerator<int> s_items;
            {{members}}
            public static int Run(int value) => Edit(value);
            private static int Edit(int value) { {{edit}} }
        }
        """;

    [Theory]
    [MemberData(nameof(Lasting))]
    public void KeepsWhatTheProgramMade(string name, string before, string after, int? edited) => KeepsTheProgramOrStartsItAgain(name, before, after, edited);

    [Theory]
    [MemberData(nameof(Edits))]
    public void KeepsTheProgramOrStartsItAgain(string name, string before, string after, int? edited)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var memory = new UnitStoreMemory();
            var running = Compile(assets, memory, target, before);
            var edit = Compile(assets, memory, target, after);

            Assert.True((edit.Patch is null) == (edited is null), $"{name}: {edit.RestartReason ?? "patched"}");
            if (edit.Patch is null)
                Assert.False(string.IsNullOrEmpty(edit.RestartReason));
            else
                Assert.Equal(edited, programs.Run(assets.Directory, target, running, [edit.Patch], 3)[1]);
        }
    }

    private static string Sorted(string comparer) => $"int[] values = [2, 3, 1]; Array.Sort(values, new {comparer}()); return values[0];";

    private static string Class(string types, string edit = "return s_item.First;") => $$"""
        using System;
        {{types}}
        public static class EntryPoint
        {
            private static readonly Item s_item = new();
            private static Func<int> s_kept;
            public static int Run(int value) => Edit(value);
            private static int Edit(int value) { {{edit}} }
        }
        """;

    private ModuleCompilationResult Compile(TestAssets assets, UnitStoreMemory memory, WasmTarget target, string source)
    {
        var options = new CompilerOptions(assets.CompileSourceWithPortablePdb(Program, source), [assets.CoreLib], "EntryPoint", "Run", [],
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
