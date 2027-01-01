// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using Xunit;

namespace NetWasm.Compiler.Tests;

/// <summary>
/// An edit makes the first object of a type that the program has: it boxes a struct that was only ever in a field, or makes a class
/// that code only names.
/// </summary>
public sealed class HotReloadFirstObjectTests(HotReloadProgramRunner programs)
{
    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadFirstObjects");

    [Theory]
    [InlineData("InText", "$\"at {new Point { X = value }}\".Length")]
    [InlineData("InTextWithItsOwn", "$\"at {new Named { X = value }}\".Length")]
    [InlineData("Boxed", "Ask(new Named { X = value })")]
    [InlineData("BoxedPlain", "Ask(new Point { X = value })")]
    [InlineData("Compared", "(((object)new Point { X = value }).Equals(new Point { X = 3 }) ? 1 : 2) + (((object)new Point { X = 3 }).Equals(new Point { X = 3 }) ? 10 : 20)")]
    [InlineData("InList", "new List<Point> { new() { X = value } }[0].X")]
    [InlineData("Record", "$\"{new Size(value, 2)}\".Length")]
    [InlineData("InNullable", "Ask((Point?)new Point { X = value }) + ((object)(Point?)null is null ? 1 : 2)")]
    [InlineData("AsItsInterface", "Sides(new Sided { Count = value })")]
    [InlineData("AsAnInterfaceNothingNamed", "((IUnasked)new Sided { Count = value }).Twice()")]
    [InlineData("WithReferences", "Ask(new Holding { Name = \"n\" + value, Other = new int[3] })")]
    [InlineData("InGeneric", "s_held.Boxed(new Named { X = value })!.ToString()!.Length")]
    [InlineData("InGenericMadeToo", "new Other<Named> { Value = new Named { X = value } }.Text().Length + Ask(new Named { X = value })")]
    [InlineData("Class", "Ask(new Shape { Count = value })")]
    [InlineData("ClassWithInitializer", "Ask(new Started { Count = value })")]
    [InlineData("Array", "Count(new Point[value + 1])")]
    [InlineData("Uninitialized", "((Point)System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Point))).X + Ask(new Point { X = value })")]
    [InlineData("Enum", "Ask((Mood)(value % 2)) + Ask(Mood.Bad)")]
    [InlineData("EnumCompared", "((object)(Mood)(value % 2)).Equals(Mood.Bad) ? 1 : 2")]
    [InlineData("Delegate", "Called(new Asked(static x => x * 3), value)")]
    [InlineData("Thrown", "Caught(new Stopped { Code = value })")]
    public void IsServed(string name, string asked)
    {
        foreach (var target in (WasmTarget[])[WasmTarget.Wasm32, WasmTarget.Wasm64])
            _edits.Follow(target, name, "last, last", Source("0"), Source(asked), Source($"1000 + ({asked})"));
    }

    [Theory]
    // The program has no comparer of the struct: the first use of an instantiation that more than its own code can ask for.
    [InlineData("SearchedInList", "new List<Point> { new(), new() { X = 3 } }.IndexOf(new Point { X = 3 })")]
    // Until now only calls by the object's type reached the enum's method, and the code that calls it by name is another.
    [InlineData("EnumByName", "((object)(Mood)(value % 2)).ToString()!.Length")]
    public void IsCompiledWhole(string name, string asked)
    {
        foreach (var target in (WasmTarget[])[WasmTarget.Wasm32, WasmTarget.Wasm64])
            _edits.Follow(target, name, "whole, last", Source("0"), Source(asked), Source($"1000 + ({asked})"));
    }

    // The app keeps the first object. The same edit made again adds nothing.
    [Theory]
    [InlineData("s_kept ??= new Named { X = value }")]
    [InlineData("s_kept ??= new Shape { Count = value }")]
    [InlineData("s_kept ??= new Other<Named> { Value = new Named { X = value } }.Text()")]
    public void IsServedAgainAfterItWasTakenBack(string made)
    {
        foreach (var target in (WasmTarget[])[WasmTarget.Wasm32, WasmTarget.Wasm64])
            _edits.Follow(target, made, "last, last, last, last", Source("0"), Source($"Ask({made})"), Source("0"), Source($"Ask({made})"), Source($"1000 + Ask({made})"));
    }

    // Nothing in the later versions makes one, and the page has one still, which answers as before. A finalizer is compiled whole.
    [Theory]
    [InlineData(WasmTarget.Wasm32)]
    [InlineData(WasmTarget.Wasm64)]
    public void IsHeldThroughAWholeCompile(WasmTarget target)
    {
        const string Held = "(s_kept?.ToString() ?? \"named 3\").Length";
        _edits.Follow(target, "Held", "last, last, whole, last",
            Source("0"), Source("(s_kept ??= new Named { X = 3 }) is null ? 1 : 2"), Source("2"), Source(Held + " + (new Ended { Count = value } is null ? 1 : 0)"), Source("7 + " + Held));
    }

    private static string Source(string asked) => $$"""
        using System;
        using System.Collections.Generic;

        public struct Point { public int X; public int Y; }
        public struct Named { public int X; public override string ToString() => "named " + X; public override int GetHashCode() => X + 7; }
        public record struct Size(int Width, int Height);
        public struct Holding { public string Name; public object Other; public override string ToString() => Name + ((int[])Other).Length; }
        public interface ISided { int Sides(); }
        public interface IUnasked { int Twice(); }
        public struct Sided : ISided, IUnasked { public int Count; public int Sides() => Count + 4; public int Twice() => Count * 2; }
        public sealed class Square : ISided { public int Sides() => 4; }
        public class Shape { public int Count; public override string ToString() => "shape " + Count; }
        public sealed class Started { private static readonly int s_first = "first".Length; public int Count; public override string ToString() => "started " + (Count + s_first); }
        public sealed class Ended { public int Count; ~Ended() { } }
        public sealed class Held<T> { public T Value; public object? Boxed(T one) => one; }
        public sealed class Other<T> { public T Value; public string Text() => Value!.ToString()!; }
        public enum Mood { Good, Bad }
        public enum Shown { One, Two }
        public delegate int Asked(int value);
        public sealed class Stopped : Exception { public int Code; }

        public static class EntryPoint
        {
            private static Point s_point;
            private static Named s_named;
            private static Size s_size = new(1, 2);
            private static Holding s_holding;
            private static Sided s_sided;
            private static Shape? s_shape;
            private static Started? s_started;
            private static Mood s_mood;
            private static Asked? s_asked;
            private static readonly Held<Named> s_held = new();
            private static readonly Other<int> s_other = new();
            private static readonly List<int> s_list = [1, 2];
            private static object? s_kept;

            private static int Ask(object? one) => one is null ? 1 : one.ToString()!.Length + one.GetHashCode() % 5 * 0 + (one.Equals(one) ? 10 : 20);
            private static int Sides(ISided one) => one.Sides();
            private static int Count(Array all) => all.Length + all.Rank;
            private static int Called(Asked? asked, int value) => asked is null ? 5 : asked(value);
            private static int Caught(Exception? thrown) { try { if (thrown is not null) throw thrown; return 1; } catch (Stopped stopped) { return 10 + stopped.Code; } catch (Exception) { return 3; } }
            private static int Made() => System.Runtime.CompilerServices.RuntimeHelpers.GetUninitializedObject(typeof(Square)).GetHashCode() * 0;
            private static int Edit(int value) => {{asked}};
            public static int Run(int value)
            {
                (s_point.X, s_named.X, s_holding.Name, s_sided.Count, s_mood) = (value, value, "", value, (Mood)(value % 2));
                object boxed = Shown.Two;
                var known = Ask(boxed) + Ask("text") + Ask(new Square()) + $"{boxed}{value}".Length + Sides(new Square()) + Count(new int[2]) + Called(s_asked, value) + Caught(null) + Made();
                var fields = s_point.X + s_named.X + s_size.Width + s_holding.Name.Length + s_sided.Count + (s_shape is null ? 1 : s_shape.Count) + (s_started is null ? 1 : s_started.Count) + (int)s_mood + s_list.IndexOf(2);
                return Edit(value) + known + fields + (s_held.Value.X == 0 ? 1 : 2) + (s_other.Value + s_other.Text()).Length;
            }
        }
        """;
}
