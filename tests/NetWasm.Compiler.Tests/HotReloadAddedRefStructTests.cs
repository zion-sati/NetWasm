// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// A ref struct lives in locals and arguments only: no box, no array and no field of an object. Those of the library, such as a span, come
// with the first of their kind for a type. Every collection of an added type brings one.
public sealed class HotReloadAddedRefStructTests(HotReloadProgramRunner programs)
{
    private const string Types = """
        public class Leaf { public int Side = 3; }
        public struct Point { public int X; public string Name; }
        public interface ICounted { int Count { get; } }
        public ref struct Cursor
        {
            private ref int _at;
            private readonly Span<string> _names;
            public Cursor(ref int at, Span<string> names) { _at = ref at; _names = names; }
            public int Next() { _names[0] = "n" + _at; return ++_at; }
            public void Dispose() => _at = 50;
        }
        public ref struct Window : ICounted { public ReadOnlySpan<Leaf> Leaves; public int Count => Leaves.Length; }
        """;
    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadAddedRefStructs");

    [Theory]
    [InlineData("Seen(new Leaf[] { new Leaf { Side = value }, new Leaf() })")]
    [InlineData("new Span<Point>(new Point[] { new Point { X = value }, new Point { X = 5 } }).Slice(1)[0].X")]
    [InlineData("new List<Leaf> { new Leaf(), null }.IndexOf(null) + new List<Leaf> { new Leaf { Side = value } }.ToArray()[0].Side")]
    [InlineData("Ordered(new List<Leaf> { new Leaf { Side = 9 }, new Leaf { Side = value } })")]
    public void OfTheLibraryIsServed(string asked) => Follow(asked);

    // It holds references into objects, which nothing else may hold when a collection starts.
    [Theory]
    [InlineData("Moved(value)")]
    [InlineData("Used(value)")]
    [InlineData("Counted(new Window { Leaves = new Leaf[] { new Leaf(), new Leaf() } })")]
    [InlineData("(typeof(Cursor).IsByRefLike ? 10 : 20) + typeof(Cursor).Name.Length")]
    public void OfTheProgramIsServed(string asked) => Follow(asked);

    // That compile starts from the types the edits before it added. The class with a finalizer is what takes it.
    [Fact]
    public void AWholeCompileThatFollowsTakesItAsOne()
    {
        const string Asked = "Moved(value)", Ended = "public sealed class Ended { public int At = 7; ~Ended() { } }";
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            _edits.Follow(target, Asked, "last, whole, last", Source("", "", "0"), Source(Types, Uses, Asked), Source(Types + Ended, Uses, $"new Ended().At + {Asked}"), Source(Types + Ended, Uses, $"new Ended().At * 2 + {Asked}"));
    }

    private void Follow(string asked)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            _edits.Follow(target, asked, "last, last", Source("", "", "0"), Source(Types, Uses, asked), Source(Types, Uses, $"1000 + ({asked})"));
    }

    private const string Uses = """
        private static int Seen(ReadOnlySpan<Leaf> leaves) { var sum = 0; foreach (var leaf in leaves) { Filled(20); sum += leaf.Side; } return sum; }
        private static int Ordered(List<Leaf> leaves) { leaves.Sort((one, other) => one.Side - other.Side); return leaves[0].Side; }
        private static int Moved(int value)
        {
            var cursor = new Cursor(ref new int[] { 1, value, 3 }.AsSpan()[1], new string[2]);
            Filled(50);
            return cursor.Next() * 10 + cursor.Next();
        }
        private static int Used(int value)
        {
            var at = value;
            var names = new string[1];
            using (var cursor = new Cursor(ref at, names)) { Filled(50); cursor.Next(); }
            return at + names[0].Length;
        }
        private static int Counted<T>(T counted) where T : ICounted, allows ref struct => counted.Count;
        """;

    private static string Source(string types, string uses, string asked) => $$"""
        using System;
        using System.Collections.Generic;

        public struct Seen { public int Side; }
        {{types}}
        public static class EntryPoint
        {
            {{uses}}
            private static int Filled(int count) { var filled = new List<string>(); for (var item = 0; item < count; item++) filled.Add("i" + item); return filled.Count; }
            private static bool Same<T>(T first, T second) => EqualityComparer<T>.Default.Equals(first, second);
            private static int Sorted(List<string> names) { names.Sort((one, other) => one.Length - other.Length); return names.IndexOf("b") + names.ToArray().Length + new Span<int>(new int[3]).Length; }
            private static int Known(object seen) => (seen.Equals(new Seen()) ? 1 : 2) + seen.GetType().Name.Length + (Same<object>(seen, null) ? 3 : 4);
            private static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) + Known(new Seen { Side = value }) + Filled(3) + Sorted(new List<string> { "aa", "b" });
        }
        """;
}
