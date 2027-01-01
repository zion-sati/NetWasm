// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.Tests;

// The first array of a type, and the first use of an array as a collection of its elements.
public sealed class HotReloadAddedArrayTests(HotReloadProgramRunner programs)
{
    private const string Types = "public class Leaf : Shape { public int Side = 3; public override int Area() => Side; } public sealed class Rose : Leaf { public override int Area() => 5; } public struct Point { public int X; public string Name; public override string ToString() => Name + X; }";
    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadAddedArrays");

    [Theory]
    [InlineData("new Leaf[3].Length + new Leaf[] { new Leaf { Side = value }, new Rose() }[1].Area()", "last, last")]
    [InlineData("Sum(new Leaf[] { new Leaf { Side = value }, new Rose() })", "last, last")]
    [InlineData("new Point[] { new Point { X = value, Name = \"p\" } }[0].ToString().Length", "last, last")]
    // The program has no long.
    [InlineData("new long[] { value, 4 }.Length", "whole, last")]
    [InlineData("new Leaf[2][] { new Leaf[1], null }.Length", "last, last")]
    // The code of the program keeps the number of each reference to a method of such an array, so a new one changes its shape (ModuleShapeFingerprinter).
    [InlineData("new Leaf[2, 3].Length", "restart, last")]
    // The first question for the name of a type is compiled whole.
    [InlineData("((object)new Leaf[1]).GetType().Name.Length * 10 + (((object)new Leaf[1]) is Shape[] ? 1 : 2) + (((object)new Shape[1]) is Leaf[] ? 3 : 4)", "whole, last")]
    // So is the first copy of an array, which the library makes.
    [InlineData("((System.Collections.IList)new Leaf[4]).Count + ((System.ICloneable)new Point[2]).Clone().GetHashCode() * 0", "whole, last")]
    [InlineData("Total(new Leaf[] { new Leaf { Side = value }, new Rose() })", "last, last")]
    // Nothing in the program asks an object whether it is an IEnumerable<Shape>.
    [InlineData("Count<Leaf>(new Leaf[] { new Leaf(), new Rose() }) + Count<Shape>(new Shape[3])", "whole, last")]
    [InlineData("Count<Leaf>(new Leaf[] { new Leaf(), new Rose() }) + Count<string>(new string[3])", "last, last")]
    [InlineData("new List<Leaf> { new Leaf { Side = value }, new Rose() }[1].Area()", "last, last")]
    // One that adds no array leaves the program's own as they are.
    [InlineData("((object)new Leaf()).GetType() == typeof(Leaf) ? value : 4", "last, last")]
    public void AnEditMakesAnArray(string asked, string served)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            _edits.Follow(target, asked, served, Source("", "0"), Source(Types, asked), Source(Types, $"1000 + ({asked})"));
        }
    }

    // It is an IEnumerable of its element, and of its base classes, by the new interface too.
    [Theory]
    [InlineData("Count<Square>(s_squares) * 10 + Count<IOther>(s_squares)", "last, last")]
    [InlineData("s_squares is IReadOnlyList<Square> list ? list.Count + list[0].Area() : 0", "last, last")]
    [InlineData("s_numbers is IList<uint> ? 1 : 2", "last, last")]
    // Or an array of what its elements convert to, whose type the edit adds.
    [InlineData("s_squares is IOther[] others ? others.Length : 7", "last, last")]
    [InlineData("s_numbers is uint[] numbers ? numbers.Length : 7", "last, last")]
    public void AnArrayOfTheProgramBecomesACollection(string asked, string served)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            _edits.Follow(target, asked, served, Source("", "0"), Source("", asked), Source("", $"1000 + ({asked})"));
        }
    }

    // A program that can list a type's interfaces says the same of an array that an edit adds, and of one it has, as a new build's would.
    [Theory]
    [InlineData("Listed(new Leaf[1])", "last, last")]
    [InlineData("Listed(new Point[1]) + Listed(new Leaf[1][])", "last, last")]
    [InlineData("Count<Square>(s_squares) + Listed(s_squares)", "last, last")]
    [InlineData("(s_numbers is IList<int> ? 1 : 2) + Listed(s_numbers)", "last, last")]
    public void TheInterfacesOfAnArrayAreListed(string asked, string served)
    {
        const string Lists = "private static int Listed(object item) { var sum = 0; foreach (var type in item.GetType().GetInterfaces()) sum += 100 + type.Name.Length * type.GetGenericArguments().Length; return sum; }";
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            _edits.Follow(target, asked, served, Listing("", "0"), Listing(Types, asked), Listing(Types, $"1000 + ({asked})"));
        }

        static string Listing(string types, string asked) => Source(types, asked).Replace("private static int Edit(", Lists + "\n    private static int Edit(", StringComparison.Ordinal)
            .Replace("=> Edit(value) +", "=> Edit(value) + Listed(s_squares) + Listed(\"\") +", StringComparison.Ordinal);
    }

    // The code behind these calls has a case for each kind of array that the program has.
    [Theory]
    [InlineData("Moved(new Leaf[] { new Leaf { Side = value }, null }) + Moved(new Point[] { new Point { X = value }, default(Point) })", "last, last")]
    // The program boxes no short: the case for one comes with the edit.
    [InlineData("Moved(new short[] { 5, 6 }) + System.Buffer.ByteLength(new short[3])", "last, last")]
    public void AnElementIsReadAndWrittenByTheArraysType(string asked, string served)
    {
        const string Moves = "private static int Moved(System.Array items) { items.SetValue(items.GetValue(0), 1); return items.GetValue(1) is { } moved && moved.Equals(items.GetValue(0)) ? moved.ToString().Length : 8; }";
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            _edits.Follow(target, asked, served, Moving("", "0"), Moving(Types, asked), Moving(Types, $"1000 + ({asked})"));
        }

        static string Moving(string types, string asked) => Source(types, asked).Replace("private static int Edit(", Moves + "\n    private static int Edit(", StringComparison.Ordinal)
            .Replace("=> Edit(value) +", "=> Edit(value) + Moved(new[] { \"c\", \"d\" }) + Moved(new[] { value, 4 }) + System.Buffer.ByteLength(new int[2]) +", StringComparison.Ordinal);
    }

    // Array.CreateInstance makes one of a shared type where the program has no array type of the element. The runtime knows by a table what
    // it converts to, and a page that is opened on the edit's own build reads the same table.
    [Theory]
    [InlineData("s_made is Round[] rounds ? rounds.Length : 7", "last, last")]
    [InlineData("s_made is IReadOnlyList<Round> rounds ? rounds.Count : 7", "last, last")]
    [InlineData("(s_made is Round[] ? 1 : 2) + (Made(typeof(Leaf)) is Leaf[] leaves ? leaves.Length * 10 : 70)", "last, last")]
    public void AnArrayOfASharedTypeConvertsToAnAddedOne(string asked, string served)
    {
        const string Leaf = "public sealed class Leaf : Shape { public override int Area() => 7; }";
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            _edits.Follow(target, asked, served, WithShared("", "0"), WithShared(Leaf, asked), WithShared(Leaf, $"100 + ({asked})"));
    }

    private static string WithShared(string types, string asked) => $$"""
        using System;
        using System.Collections.Generic;

        public abstract class Shape { public abstract int Area(); }
        public sealed class Round : Shape { public override int Area() => 2; }
        {{types}}
        public static class EntryPoint
        {
            private static readonly object s_made = Made(typeof(Round));
            private static Array Made(Type element) => Array.CreateInstance(element, 3);
            private static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) + new Round().Area() + (s_made is Shape[] shapes ? shapes.Length : 9) + new List<Shape> { new Round() }.Count;
        }
        """;

    // What added types convert to is registered there by itself.
    [Fact]
    public void AProgramWithoutTypeObjectsTakesAnAddedArray()
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
        {
            _edits.Follow(target, "no type objects", "last, last", WithoutTypes("", "0"),
                WithoutTypes(Leaf, "Total(new Leaf[] { new Leaf(), new Leaf() })"), WithoutTypes(Leaf, "10 + Total(new Leaf[] { new Leaf(), new Leaf() })"));
        }
    }

    private const string Leaf = "public sealed class Leaf : Shape { public override int Area() => 7; }";

    private static string WithoutTypes(string types, string asked) => $$"""
        using System.Collections.Generic;

        public abstract class Shape { public abstract int Area(); }
        public sealed class Square : Shape { public override int Area() => 2; }
        {{types}}
        public static class EntryPoint
        {
            private static int Total(IEnumerable<Shape> shapes) { var sum = 0; foreach (var shape in shapes) sum += shape.Area(); return sum; }
            private static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) + Total(new Shape[] { new Square() });
        }
        """;

    private static string Source(string types, string asked) => $$"""
        using System.Collections.Generic;

        public interface IOther { }
        public abstract class Shape { public abstract int Area(); }
        public sealed class Square : Shape, IOther { public override int Area() => 2; }
        public struct Seen { public int Side; }
        {{types}}
        public static class EntryPoint
        {
            private static readonly object s_squares = new Square[] { new Square(), new Square() };
            private static readonly object s_numbers = new int[3];
            private static int Sum(Shape[] shapes) { var sum = 0; foreach (var shape in shapes) sum += shape.Area(); return sum; }
            private static int Total(IEnumerable<Shape> shapes) { var sum = 0; foreach (var shape in shapes) sum += shape.Area(); return sum; }
            private static int Count<T>(object items) { var count = 0; foreach (var item in (IEnumerable<T>)items) count++; return count; }
            private static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) + Sum(new Shape[] { new Square() }) + Total(new Shape[] { new Square() }) + Count<string>(new[] { "a" }) +
                new List<string> { "b" }.Count + (((object)new Seen { Side = value }).Equals(new Seen { Side = value }) ? 1 : 2);
        }
        """;
}
