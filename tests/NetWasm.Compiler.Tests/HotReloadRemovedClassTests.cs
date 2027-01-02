// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata.Inputs;
using NetWasm.Compiler.Pipeline;
using NetWasm.Compiler.Pipeline.HotReload;
using NetWasm.Compiler.Wasm.Units;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.Extensions.DependencyInjection.Extensions;
using NetWasm.TestInfrastructure;
using Xunit;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

/// <summary>
/// A class that an edit takes away is gone from the source, and its objects are still in the running program: they do what they did,
/// and no name finds the class any more. The compiler has the last build's file, as the loaded one does.
/// </summary>
public sealed class HotReloadRemovedClassTests(HotReloadProgramRunner programs)
{
    private const string Program = "HotReloadRemovedClassProgram";
    private const string Circle = "public sealed class Circle : Shape { public int R = 10; public override int Area() => R; public override int Twice() => R + R; public override string ToString() => \"circle\"; }";
    private const string Square = "public sealed class Square : Shape { public override int Area() => 200; public override string ToString() => \"square\"; }";
    private const string Ring = "public sealed class Ring : INamed { public int R = 7; public int Name() => R; }";
    private const string Cube = "public sealed class Cube : INamed { public int Name() => 300; }";
    private const string Counting = "public sealed class Circle : Shape { private static readonly Func<int, int> Next = one => one + 1; private Func<int> _more = () => 1; public override int Area() => Next(10) + _more(); }";
    private const string Round = "public class Oval : Round { public int R = 9; } public abstract class Round : Shape { public override int Area() => 20; public override string ToString() => \"oval\"; }";
    private const string Many = "public sealed class Many<T> : Shape { private T[] _all = new T[8]; public override int Area() => _all.Length; }";
    private const string Point = "public struct Point { public int X; public override string ToString() => \"point\"; }";
    private const string Hue = "public enum Hue { Deep }";
    private const string Add = "Kept.Add(new Circle()); ";

    // Every edit is served, and the program shows the values.
    public static TheoryData<string, string[], int[]> Kept { get; } = new()
    {
        { "alive in a list of its base", [Source(Add + "return Sum();", Circle), Source("return Sum();"), Source("Kept.Add(new Square()); return Sum();", Square),
            Source(Add + "return Sum();", Square + Circle), Source("return Sum() + 1;", Square)], [10, 10, 210, 220, 221] },
        { "its text", [Source(Add + "return Text();", Circle), Source("return Text();"), Source("Kept.Add(new Square()); return Text();", Square)], [6, 6, 12] },
        { "as an interface", [Source("Names.Add(new Ring()); return All();", Ring), Source("return All();"), Source("Names.Add(new Cube()); return All();", Cube)], [7, 7, 307] },
        { "in a delegate", [Source(Add + "Kept.Clear(); Later = new Circle().Area; return Later() + Sum();", Circle), Source("return Later();"),
            Source("Kept.Add(new Square()); return Later() + Sum();", Square)], [10, 10, 210] },
        { "in an array of its own", [Source("Several = new Circle[] { new Circle() }; return Several[0].Area();", Circle), Source("return Several[0].Area() + Several.Length;")], [10, 11] },
        { "cast", [Source(Add + "return Cast(Kept[0]);", Circle), Source("return Cast(Kept[0]);"), Source("Kept.Add(new Square()); return Cast(Kept[0]) + Cast(Kept[1]);", Square)], [11, 11, 212] },
        { "names", [Source(Add + "return Listed();", Circle), Source("return Listed();"), Source(Add + "return Listed() + 1000;", Circle), Source("return Listed();")], [611, 600, 1611, 600] },
        { "back with other code", [Source(Add + "return Sum();", Circle), Source("return Sum();"), Source(Add + "return Sum();", Circle.Replace("Area() => R;", "Area() => R * 3;", StringComparison.Ordinal))], [10, 10, 60] },
        { "with a lambda", [Source(Add + "return Sum();", Counting), Source("return Sum();"), Source("Kept.Add(new Square()); return Sum();", Square)], [12, 12, 212] },
        { "with a base that goes too", [Source("Kept.Add(new Oval()); return Sum() + Text();", Round), Source("return Sum() + Text();"), Source("Kept.Add(new Square()); return Sum() + Text();", Square)], [24, 24, 230] },
        { "generic", [Source("Kept.Add(new Many<int>()); return Sum();", Many), Source("return Sum();"), Source("Kept.Add(new Square()); return Sum();", Square)], [8, 8, 208] },
        { "a boxed struct", [Source("Things.Add(new Point()); return Things[0].ToString()!.Length;", Point), Source("return Things[0].ToString()!.Length + 1;")], [5, 6] },
        { "a boxed enum", [Source("Things.Add(Color.Green); return Things[0].ToString()!.Length;", "public enum Color { Red, Green }"), Source("return Things[0].ToString()!.Length + 1;")], [5, 6] },
        { "a boxed enum that comes back with a member more", [Source("Things.Add(Color.Green); return Things[0].ToString()!.Length;", "public enum Color { Red, Green }"), Source("return Things[0].ToString()!.Length + 1;"),
            Source("Things.Add(Color.Violet); return Things[0].ToString()!.Length * 10 + Things[1].ToString()!.Length;", "public enum Color { Red, Green, Violet }")], [5, 6, 56] },
        // Its value has no name any more.
        { "a boxed enum that comes back with a member less", [Source("Things.Add(Color.Green); return Things[0].ToString()!.Length;", "public enum Color { Red, Green }"), Source("return Things[0].ToString()!.Length + 1;"),
            Source("Things.Add(Color.Red); return Things[0].ToString()!.Length * 10 + Things[1].ToString()!.Length;", "public enum Color { Red }")], [5, 6, 13] },
        { "a boxed enum that an edit added", [Source("Things.Add(Hue.Deep); return Things[0].ToString()!.Length;", Hue), Source("Things.Add(Color.Green); return Things[1].ToString()!.Length;", Hue + "public enum Color { Red, Green }"),
            Source("return Things[1].ToString()!.Length + 1;", Hue), Source("Things.Add(Tone.Bright); return Things[1].ToString()!.Length * 10 + Things[2].ToString()!.Length;", Hue + "public enum Tone { Bright }")], [4, 5, 6, 56] },
        { "a boxed enum taken for its number", [Source("Things.Add(Color.Green); return (int)Things[0];", "public enum Color { Red, Green = 7 }"), Source("return (int)Things[0] + 1;"),
            Source("Things.Add(Hue.Deep); return (int)Things[0] * 10 + (int)Things[1];", "public enum Hue { Deep = 3 }"), Source("return (int)Things[0] * 100 + (int)Things[1];")], [7, 8, 73, 703] },
        { "a boxed enum of a smaller number", [Source("Things.Add(Color.Green); try { return (int)Things[0]; } catch (InvalidCastException) { return (byte)Things[0]; }", "public enum Color : byte { Red, Green = 200 }"),
            Source("try { return (int)Things[0]; } catch (InvalidCastException) { return (byte)Things[0] + 1; }")], [200, 201] },
        { "ten times and back", [.. Enumerable.Range(0, 21).Select(static at => at % 2 == 0 ? Source($"{Add}return Sum() + {at};", Circle) : Source($"return Sum() + {at};"))],
            [.. Enumerable.Range(0, 21).Select(static at => (at / 2 + 1) * 10 + at)] },
    };

    [Theory]
    [MemberData(nameof(Kept))]
    public void ItsObjectsDoWhatTheyDid(string name, string[] versions, int[] expected)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var app = new App(programs, assets, target);
            var running = app.Compile(versions[0]);
            var patches = versions.Skip(1).Select((version, edit) =>
            {
                var compile = app.Compile(version);
                Assert.True(compile.Patch is not null, $"{name}, {target}, edit {edit + 1}: {compile.RestartReason}");
                Assert.True(compile.PatchedLastCompile, $"{name}, {target}, edit {edit + 1}: compiled whole");
                return compile.Patch!;
            }).ToArray();

            Assert.Equal(expected, programs.Run(assets.Directory, target, running, patches, 3, $"{Program}.wasm.type-symbols"));
        }
    }

    // What needs the class again, or more of it than the program has, starts the app again, and so does any whole compile.
    public static TheoryData<string, string> Restarts { get; } = new()
    {
        { "a method of it that has no function", "return Kept[0].Twice();" },
        { "a compile of the whole program", "return Sum() + new Dictionary<long, Shape>().Count;" },
    };

    [Theory]
    [MemberData(nameof(Restarts))]
    public void WhatNeedsTheClassAgainStartsTheAppAgain(string name, string after)
    {
        using var assets = TestAssets.Create();
        var app = new App(programs, assets, WasmTarget.Wasm32);
        app.Compile(Source(Add + "return Sum();", Circle));
        Assert.NotNull(app.Compile(Source("return Sum();")).Patch);

        var edit = app.Compile(Source(after));

        Assert.True(edit.Patch is null, name);
        Assert.False(edit.PatchedLastCompile);
        Assert.Contains("Circle", edit.RestartReason, StringComparison.Ordinal);
    }

    // The object made before has the field's default, as after any edit that adds a field. Such an edit is compiled whole.
    [Fact]
    public void AClassThatComesBackWithAnotherFieldHasIt()
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var app = new App(programs, assets, target);
            var running = app.Compile(Source(Add + "return Sum();", Circle));
            var removed = app.Compile(Source("return Sum();"));
            var back = app.Compile(Source(Add + "return Sum();", Circle.Replace("Area() => R;", "Area() => R + S; public int S = 1;", StringComparison.Ordinal)));

            Assert.Equal([10, 10, 21], programs.Run(assets.Directory, target, running, [removed.Patch!, back.Patch!], 3));
        }
    }

    // The object made before answers as the class does now.
    [Theory]
    [InlineData("public override int Twice() => 1;", "", 1, 40)]
    [InlineData("", "public override int Twice() => 1;", 20, 2)]
    public void AClassThatComesBackWithOtherOverridesHasThem(string before, string after, int first, int last)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            using var assets = TestAssets.Create();
            var app = new App(programs, assets, target);
            var running = app.Compile(Source(Add + "return Sum() - 10 + Kept[0].Twice();", With(before)));
            var removed = app.Compile(Source("return Sum();"));
            Assert.True(removed.Patch is not null, removed.RestartReason);
            var back = app.Compile(Source(Add + "return Kept[0].Twice() + Kept[1].Twice();", With(after)));
            Assert.True(back.Patch is not null, back.RestartReason);

            Assert.Equal([first, 10, last], programs.Run(assets.Directory, target, running, [removed.Patch!, back.Patch!], 3));
        }

        static string With(string twice) => Circle.Replace("public override int Twice() => R + R;", twice, StringComparison.Ordinal);
    }

    // The objects of the class have the fields and the interfaces that it had.
    [Theory]
    [InlineData("public int R = 10; public override int Area() => R; public override int Twice() => R + R;",
        "public long R = 10; public override int Area() => (int)R; public override int Twice() => 1;")]
    [InlineData("public sealed class Circle : Shape", "public sealed class Circle : Shape, INamed")]
    public void AClassThatComesBackAsAnotherIsNotTheOldOne(string before, string after)
    {
        using var assets = TestAssets.Create();
        var app = new App(programs, assets, WasmTarget.Wasm32);
        app.Compile(Source(Add + "return Sum() + Kept[0].Twice();", Circle));
        Assert.NotNull(app.Compile(Source("return Sum();")).Patch);

        var edit = app.Compile(Source(Add + "return Sum() + Kept[1].Twice();", Circle.Replace(before, after, StringComparison.Ordinal).Replace("Circle : Shape, INamed {", "Circle : Shape, INamed { public int Name() => 1;", StringComparison.Ordinal)));

        Assert.Null(edit.Patch);
        Assert.NotNull(edit.RestartReason);
    }

    private static string Source(string edit, string types = "") => $$"""
        using System;
        using System.Collections.Generic;
        public abstract class Shape { public abstract int Area(); public virtual int Twice() => Area() * 2; }
        public interface INamed { int Name(); }
        {{types}}
        public static class EntryPoint
        {
            private static readonly List<Shape> Kept = new();
            private static readonly List<INamed> Names = new();
            private static Shape[] Several = new Shape[0];
            private static readonly List<object> Things = new();
            private static Func<int>? Later;
            public static int Run(int value) { {{edit}} }
            private static int Sum() { var sum = 0; foreach (var shape in Kept) sum += shape.Area(); return sum; }
            private static int All() { var sum = 0; foreach (var one in Names) sum += one.Name(); return sum; }
            private static int Text() { var sum = 0; foreach (var shape in Kept) sum += shape.ToString()!.Length; return sum; }
            private static int Cast(object kept) => kept is Shape shape ? shape.Area() + 1 : 0;
            private static int Listed()
            {
                var listed = 0;
                foreach (var type in typeof(EntryPoint).Assembly.GetTypes()) if (type.Name == "Circle") listed++;
                var own = Kept[0].GetType();
                return listed + (Type.GetType("Circle") is null ? 0 : 10) + own.Name.Length * 100 + (own.IsGenericParameter || !own.IsTypeDefinition ? 5000 : 0);
            }
        }
        """;

    // An app that is edited, compiled each time by a compiler that has the last build's file.
    private sealed class App(HotReloadProgramRunner programs, TestAssets assets, WasmTarget target) : ILastAssemblyFileReader
    {
        private readonly UnitStoreMemory _memory = new();
        private ImmutableArray<byte>? _last;

        public ImmutableArray<byte>? Read(string assembly, InputFingerprint content) => assembly == Program ? _last : null;

        public ModuleCompilationResult Compile(string source)
        {
            var path = assets.CompileSourceWithPortablePdb(Program, source);
            var options = new CompilerOptions(path, [assets.CoreLib], "EntryPoint", "Run", [new("run", "EntryPoint", "Run")], Target: target, Optimization: FinalWasmOptimization.O0,
                EmitTypeNames: true,
                WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"), WitWorld: "netwasm:platform/platform@1.0.0")
            {
                HotReloadAssemblies = [Program],
                Collector = programs.Collector,
                IntermediateOutputPath = Program,
                CompiledUnits = true,
            };
            using var services = new ServiceCollection().AddNetWasmCompiler().UseUnitMemory(_memory).Replace(ServiceDescriptor.Singleton<ILastAssemblyFileReader>(this)).BuildServiceProvider();
            var compiled = services.GetRequiredService<INetWasmModuleCompiler>().Compile(options);
            _last = [.. File.ReadAllBytes(path)];
            return compiled;
        }
    }
}
