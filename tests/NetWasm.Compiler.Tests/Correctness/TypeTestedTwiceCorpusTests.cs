// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Generic code that tests a value's type and then casts it: for a class, an interface, an array and a value type, with the
// variable stored again between the two, in a loop, in a handler and through its address. OfType and Cast over arrays of
// references, of numbers and of two dimensions, with an element of another class, and an array's enumerator moved by hand
// before its start and past its end. Objects that count in native integers and stay in one method. Every result matches
// desktop on every profile and target.
public sealed class TypeTestedTwiceCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        #nullable disable
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.TypeTestedTwice;

        public interface INamed { int Size { get; } }

        public class Shape(int size) : INamed
        {
            public int Size => size;
            public override int GetHashCode() => size * 3;
            public override string ToString() => new('s', size);
        }

        public sealed class Square(int size) : Shape(size) { public int Side => Size + 100; }

        public sealed class Steps(int count, nint step, nuint limit)
        {
            private nint _at = -1;
            private nint _unset;
            private readonly nint _step = step;
            private readonly nuint _limit = limit;
            private int _left = count;

            public bool Move()
            {
                if (_left-- == 0) return false;
                _at += _step;
                _unset++;
                return (nuint)_at < _limit;
            }

            public nint At => _at;
            public nint Moved => _unset;
        }

        public static class EntryPoint
        {
            public static int Run(int input) => input switch
            {
                0 => Things(7).OfType<string>().Sum(static text => text.Length),
                1 => Things(9).OfType<int>().Sum(),
                2 => Things(8).OfType<INamed>().Sum(static named => named.Size),
                3 => Casts(Things(6)),
                4 => Casts(["a", null, "bcd"]),
                5 => Objects(new object[] { "a", null, "bcd" }),
                6 => Objects(new int[] { 4, 5, 6 }),
                7 => Objects(new Square[] { new(1), null, new(2) }),
                8 => Objects(new object[2, 3] { { "x", 2, null }, { 4, "five", new Shape(6) } }),
                9 => Counted<string>(Things(12)),
                10 => Counted<Shape>(Things(12)),
                11 => Counted<INamed>(Things(12)),
                12 => Counted<int>(Things(12)),
                13 => Counted<int[]>([new int[3], new uint[4], new long[5], null, new int[0]]),
                14 => Replaced<Shape>(new Square(3), "no", new Square(5)),
                15 => Replaced<string>("yes", new Shape(1), "again"),
                16 => InLoop<string>(["a", "bb", 3, "cccc", null, "e"]),
                17 => InHandler<Shape>(new Square(4), 0) + InHandler<Shape>(new Square(4), 2) * 100,
                18 => ByAddress<string>("one", 5),
                19 => Moved(new object[] { "p", "qq" }),
                20 => Moved(new int[] { 3, 4 }),
                21 => Moved(Array.Empty<string>()),
                22 => Stepped(5, 3, 100),
                23 => Stepped(50, 7, 40),
                24 => Stepped(3, -2, 100),
                25 => Nested<Square>(new Square(9)) + Nested<Square>(new Shape(9)) * 1000 + Nested<Square>(null) * 100000,
                _ => 0,
            };

            private static object[] Things(int count)
            {
                var things = new object[count];
                for (var index = 0; index < count; index++)
                {
                    things[index] = (index % 6) switch
                    {
                        0 => new string('x', index + 1),
                        1 => index * 10,
                        2 => null,
                        3 => new Square(index),
                        4 => new Shape(index),
                        _ => (object)(long)index,
                    };
                }
                return things;
            }

            private static int Casts(object[] things)
            {
                var hash = 1;
                try
                {
                    foreach (var text in things.Cast<string>()) hash = Mix(hash, text?.Length ?? -1);
                }
                catch (InvalidCastException)
                {
                    hash = Mix(hash, -7);
                }
                return hash;
            }

            private static int Objects(IEnumerable things)
            {
                var hash = 1;
                foreach (var thing in things.OfType<object>()) hash = Mix(hash, thing is string text ? text.Length : thing.GetHashCode());
                foreach (var thing in things) hash = Mix(hash, thing is null ? 1 : 2);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Counted<T>(object[] things)
            {
                var kept = new List<T>();
                foreach (var thing in things)
                {
                    if (thing is T item) kept.Add(item);
                }
                var hash = kept.Count;
                foreach (var item in kept) hash = Mix(hash, item is Array array ? array.Length : item is string text ? text.Length : item.GetHashCode());
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Replaced<T>(object value, object second, object third) where T : class
            {
                var hash = 0;
                if (value is T first)
                {
                    hash = Mix(hash, first.ToString().Length);
                    value = second;
                    if (value is T other) hash = Mix(hash, other.ToString().Length);
                    else hash = Mix(hash, 50);
                    value = third;
                    if (value is T last) hash = Mix(hash, last.ToString().Length);
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InLoop<T>(object[] values) where T : class
            {
                var hash = 0;
                var value = values[0];
                if (value is T)
                {
                    for (var index = 1; index <= values.Length; index++)
                    {
                        try
                        {
                            hash = Mix(hash, ((T)value)?.ToString().Length ?? 70);
                        }
                        catch (InvalidCastException)
                        {
                            hash = Mix(hash, 80);
                        }
                        if (index < values.Length) value = values[index];
                    }
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InHandler<T>(object value, int divisor) where T : class, INamed
            {
                var hash = 1;
                if (value is T)
                {
                    try
                    {
                        hash = 10 / divisor;
                        value = null;
                        hash = Mix(hash, ((T)value)?.Size ?? 3);
                    }
                    catch (DivideByZeroException)
                    {
                        hash = Mix(hash, ((T)value).Size);
                    }
                    finally
                    {
                        hash = Mix(hash, value is T item ? item.Size : 9);
                    }
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ByAddress<T>(object value, object other) where T : class
            {
                if (value is not T) return -1;
                Put(ref value, other);
                try
                {
                    return ((T)value).ToString().Length;
                }
                catch (InvalidCastException)
                {
                    return 77;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Put(ref object place, object value) => place = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nested<T>(object value) where T : Shape
            {
                if (value is T first)
                {
                    if (value is T second && ReferenceEquals(first, second)) return ((T)value).Size + (value as T).Size;
                    return 1;
                }
                return value is Shape shape ? shape.Size : 2;
            }

            private static int Moved(IEnumerable things)
            {
                var moves = things.GetEnumerator();
                var hash = Current(moves, 1);
                while (moves.MoveNext()) hash = Current(moves, hash);
                hash = Current(moves, hash);
                hash = Mix(hash, moves.MoveNext() ? 1 : 0);
                moves.Reset();
                hash = Current(moves, hash);
                if (moves.MoveNext()) hash = Current((IEnumerator)((ICloneable)moves).Clone(), hash);
                return hash;
            }

            private static int Current(IEnumerator moves, int hash)
            {
                try
                {
                    return Mix(hash, moves.Current is string text ? text.Length : (int)moves.Current);
                }
                catch (InvalidOperationException)
                {
                    return Mix(hash, 90);
                }
            }

            private static int Stepped(int count, int step, int limit)
            {
                var steps = new Steps(count, step, (nuint)limit);
                var hash = (int)steps.At;
                while (steps.Move()) hash = Mix(hash, (int)steps.At);
                return Mix(Mix(hash, (int)steps.At), (int)steps.Moved);
            }

            private static int Mix(int hash, int value) => unchecked(hash * 31 + value);

            public static int Trace() => 0;
        }
        """;

    [Fact]
    public void TestsAndCastsMatchDesktopAcrossCompilerProfilesAndTargets() =>
        runner.Run(new("TypeTestedTwiceCorpus", "NetWasm.Correctness.TypeTestedTwice", Source, [.. Enumerable.Range(0, 26)])
        {
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });
}
