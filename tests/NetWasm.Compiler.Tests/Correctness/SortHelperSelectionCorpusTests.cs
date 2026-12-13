// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// The sort helper each element type gets, and the folds that choose it, give desktop .NET's answers: sorting and
// searching through the generic helper for a T that implements IComparable<T> (strings, user structs and classes
// with nulls, keys with items), through the comparer helper for one that does not (only IComparable, or neither),
// the non-generic Array.Sort and Array.BinarySearch over every primitive element type, enums, mismatched items and a
// non-zero lower bound, and Type.IsAssignableFrom and IsAssignableTo over closed types, written with typeof (which
// the compiler folds) and through a method that receives the types as values. Each case returns a hash of its
// result, or a code for the exception it threw.
public sealed class SortHelperSelectionCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void SortHelpersAndAssignabilityMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "SortHelperSelectionCorpus",
            "NetWasm.Correctness.SortHelperSelection",
            Source,
            [.. Enumerable.Range(0, 21)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });

    internal const string Source = """
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.SortHelperSelection;

        public enum Shade : short { Dark = -3, Dim = 1, Light = 7, Bright = 40 }

        public enum Plain { Zero, One, Two }

        public readonly struct Point : IComparable<Point>
        {
            public Point(int x, int y) { X = x; Y = y; }
            public int X { get; }
            public int Y { get; }
            public int CompareTo(Point other) => X != other.X ? X.CompareTo(other.X) : Y.CompareTo(other.Y);
        }

        public sealed class Box : IComparable<Box>
        {
            public Box(int value) => Value = value;
            public int Value { get; }
            public int CompareTo(Box? other) => other is null ? 1 : Value.CompareTo(other.Value);
        }

        public sealed class Legacy : IComparable
        {
            public Legacy(int value) => Value = value;
            public int Value { get; }
            public int CompareTo(object? other) => other is Legacy legacy ? Value.CompareTo(legacy.Value) : 1;
        }

        public sealed class Incomparable
        {
        }

        public static class Outer
        {
            public sealed class Inner
            {
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input) => input switch
            {
                0 => SortStrings(),
                1 => SortComparableStructs(),
                2 => SortComparableClassesWithNulls(),
                3 => SortNonGenericComparableOnly(),
                4 => SortIncomparable(),
                5 => SortKeysWithItems(),
                6 => SortEveryPrimitiveAsArray(),
                7 => SortEnumsAsArray(),
                8 => SearchEveryPrimitiveAsArray(),
                9 => SearchEnumsNullsAndMismatches(),
                10 => SortAndSearchNonZeroLowerBound(),
                11 => SortMismatchedItemsAsArray(),
                12 => FoldedAssignability(),
                13 => DynamicAssignability(),
                14 => FoldedAssignableTo(),
                15 => SortListsAndSpans(),
                16 => FoldedNullableAssignability(),
                17 => DynamicNullableAssignability(),
                18 => FoldedNullableAssignableTo(),
                19 => SortNullables(),
                20 => RelatedTypes(),
                _ => -1,
            };

            public static int Trace() => 0;

            private static uint s_state = 0x2545F491U;

            private static int Next(int range)
            {
                s_state ^= s_state << 13;
                s_state ^= s_state >> 17;
                s_state ^= s_state << 5;
                return (int)(s_state % (uint)range);
            }

            private static int Mix(int hash, int value) => unchecked(hash * 31 + value);

            private static int SortStrings()
            {
                var values = new string?[200];
                for (var index = 0; index < values.Length; index++)
                {
                    values[index] = index % 17 == 0 ? null : new string((char)('a' + Next(26)), 1 + Next(3)) + (char)('a' + Next(26));
                }
                Array.Sort(values);
                var hash = 17;
                foreach (var value in values)
                {
                    hash = Mix(hash, value is null ? -1 : value.Length * 1000 + value[0] * 7 + value[value.Length - 1]);
                }
                return hash;
            }

            private static int SortComparableStructs()
            {
                var values = new Point[300];
                for (var index = 0; index < values.Length; index++)
                {
                    values[index] = new Point(Next(40), Next(1000));
                }
                Array.Sort(values, 20, 250);
                var hash = 17;
                foreach (var value in values)
                {
                    hash = Mix(hash, value.X * 1000 + value.Y);
                }
                Array.Sort(values);
                foreach (var value in values)
                {
                    hash = Mix(hash, value.X * 1000 + value.Y);
                }
                return hash;
            }

            private static int SortComparableClassesWithNulls()
            {
                var values = new Box?[120];
                for (var index = 0; index < values.Length; index++)
                {
                    values[index] = index % 9 == 4 ? null : new Box(Next(50));
                }
                Array.Sort(values);
                var hash = 17;
                foreach (var value in values)
                {
                    hash = Mix(hash, value is null ? -1 : value.Value);
                }
                return hash;
            }

            private static int SortNonGenericComparableOnly()
            {
                var values = new Legacy[90];
                for (var index = 0; index < values.Length; index++)
                {
                    values[index] = new Legacy(Next(30));
                }
                Array.Sort(values);
                var hash = 17;
                foreach (var value in values)
                {
                    hash = Mix(hash, value.Value);
                }
                return hash;
            }

            private static int SortIncomparable()
            {
                var values = new[] { new Incomparable(), new Incomparable(), new Incomparable() };
                try
                {
                    Array.Sort(values);
                    return 1;
                }
                catch (InvalidOperationException exception)
                {
                    return exception.InnerException is ArgumentException ? 2 : 3;
                }
                catch (Exception)
                {
                    return 4;
                }
            }

            private static int SortKeysWithItems()
            {
                var keys = new int[150];
                var items = new string[150];
                for (var index = 0; index < keys.Length; index++)
                {
                    keys[index] = Next(60);
                    items[index] = index.ToString();
                }
                Array.Sort(keys, items);
                var hash = 17;
                for (var index = 0; index < keys.Length; index++)
                {
                    hash = Mix(hash, keys[index] * 1000 + int.Parse(items[index]));
                }
                var points = new Point[80];
                var labels = new int[80];
                for (var index = 0; index < points.Length; index++)
                {
                    points[index] = new Point(Next(10), Next(10));
                    labels[index] = index;
                }
                Array.Sort(points, labels, 5, 70);
                for (var index = 0; index < points.Length; index++)
                {
                    hash = Mix(hash, points[index].X * 100 + points[index].Y * 10 + labels[index]);
                }
                return hash;
            }

            private static int HashArray(Array array)
            {
                var hash = 17;
                foreach (var value in array)
                {
                    hash = Mix(hash, value switch
                    {
                        bool flag => flag ? 1 : 0,
                        float single => BitConverter.SingleToInt32Bits(single),
                        double number => BitConverter.DoubleToInt64Bits(number).GetHashCode(),
                        nint native => ((long)native).GetHashCode(),
                        nuint native => ((ulong)native).GetHashCode(),
                        _ => value.GetHashCode(),
                    });
                }
                return hash;
            }

            private static int SortEveryPrimitiveAsArray()
            {
                var arrays = new Array[]
                {
                    new[] { true, false, true, true, false },
                    new[] { 'q', 'a', 'Z', '0', 'a' },
                    new sbyte[] { 5, -128, 127, 0, -1 },
                    new byte[] { 200, 3, 255, 0, 3 },
                    new short[] { -300, 300, 0, short.MinValue, 7 },
                    new ushort[] { 65535, 2, 0, 400, 2 },
                    new[] { 9, int.MinValue, int.MaxValue, 0, -9 },
                    new uint[] { 4000000000, 1, 0, 77, 1 },
                    new[] { long.MaxValue, -5L, 0L, long.MinValue, 12L },
                    new ulong[] { ulong.MaxValue, 3, 0, 90, 3 },
                    new[] { float.NaN, -0.0f, 0.0f, float.NegativeInfinity, 2.5f, float.NaN, -0.0f, 1e-30f, float.PositiveInfinity },
                    new[] { 0.0, double.NaN, -0.0, -1.5, double.PositiveInfinity, double.NaN, 0.0, -0.0, double.Epsilon },
                    new nint[] { 8, -8, 0, 1000, -1 },
                    new nuint[] { 8, 2, 0, 1000, 1 },
                };
                var hash = 17;
                foreach (var array in arrays)
                {
                    Array.Sort(array);
                    hash = Mix(hash, HashArray(array));
                    Array.Sort(array, 1, array.Length - 2);
                    hash = Mix(hash, HashArray(array));
                }
                return hash;
            }

            private static int SortEnumsAsArray()
            {
                Array shades = new[] { Shade.Bright, Shade.Dark, Shade.Light, Shade.Dim, Shade.Dark };
                Array.Sort(shades);
                var hash = HashArray(shades);
                Array keys = new[] { Plain.Two, Plain.Zero, Plain.One, Plain.Zero };
                Array items = new[] { 1, 2, 3, 4 };
                Array.Sort(keys, items);
                return Mix(Mix(hash, HashArray(keys)), HashArray(items));
            }

            private static int SearchEveryPrimitiveAsArray()
            {
                var hash = 17;
                Array ints = new[] { -20, -3, 0, 4, 4, 9, 100 };
                foreach (var value in new object[] { -20, 4, 5, 101, -21, 0 })
                {
                    hash = Mix(hash, Array.BinarySearch(ints, value));
                }
                Array chars = new[] { 'a', 'c', 'e', 'g' };
                foreach (var value in new object[] { 'a', 'b', 'g', 'z' })
                {
                    hash = Mix(hash, Array.BinarySearch(chars, value));
                }
                Array doubles = new[] { double.NaN, -1.0, -0.0, 2.0, double.PositiveInfinity };
                foreach (var value in new object[] { double.NaN, 0.0, -0.0, 2.0, 3.0, double.NegativeInfinity })
                {
                    hash = Mix(hash, Array.BinarySearch(doubles, value));
                }
                Array bytes = new byte[] { 1, 2, 3, 250 };
                foreach (var value in new object[] { (byte)250, (byte)0, (byte)4 })
                {
                    hash = Mix(hash, Array.BinarySearch(bytes, value));
                }
                Array flags = new[] { false, true };
                hash = Mix(hash, Array.BinarySearch(flags, true));
                hash = Mix(hash, Array.BinarySearch(ints, 1, 4, 4));
                return hash;
            }

            private static int SearchEnumsNullsAndMismatches()
            {
                var hash = 17;
                Array shades = new[] { Shade.Dark, Shade.Dim, Shade.Light, Shade.Bright };
                hash = Mix(hash, Array.BinarySearch(shades, Shade.Light));
                hash = Mix(hash, Array.BinarySearch(shades, (Shade)2));
                Array ints = new[] { 1, 3, 5 };
                hash = Mix(hash, Array.BinarySearch(ints, null));
                hash = Mix(hash, Array.BinarySearch(ints, 1, 2, null));
                try
                {
                    hash = Mix(hash, Array.BinarySearch(ints, 3L));
                }
                catch (InvalidOperationException exception)
                {
                    hash = Mix(hash, exception.InnerException is ArgumentException ? 1001 : 1002);
                }
                Array strings = new[] { "a", "c", "e" };
                hash = Mix(hash, Array.BinarySearch(strings, "d"));
                hash = Mix(hash, Array.BinarySearch(strings, null));
                return hash;
            }

            private static int SortAndSearchNonZeroLowerBound()
            {
                var array = Array.CreateInstance(typeof(int), new[] { 7 }, new[] { 3 });
                var source = new[] { 40, -2, 15, 15, 0, 99, 8 };
                for (var index = 0; index < source.Length; index++)
                {
                    array.SetValue(source[index], index + 3);
                }
                Array.Sort(array, 4, 4);
                var hash = HashArray(array);
                Array.Sort(array);
                hash = Mix(hash, HashArray(array));
                hash = Mix(hash, Array.BinarySearch(array, 15));
                hash = Mix(hash, Array.BinarySearch(array, 16));
                hash = Mix(hash, Array.BinarySearch(array, 4, 3, 8));
                return hash;
            }

            private static int SortMismatchedItemsAsArray()
            {
                Array keys = new[] { 5, 1, 4, 1, 3 };
                Array items = new[] { 50L, 10L, 40L, 11L, 30L };
                Array.Sort(keys, items);
                var hash = Mix(HashArray(keys), HashArray(items));
                Array sameKeys = new[] { 5, 1, 4, 1, 3 };
                Array sameItems = new[] { 50, 10, 40, 11, 30 };
                Array.Sort(sameKeys, sameItems);
                hash = Mix(hash, Mix(HashArray(sameKeys), HashArray(sameItems)));
                Array doubleKeys = new[] { 2.0, double.NaN, -1.0, 0.0 };
                Array doubleItems = new[] { 1.0, 2.0, 3.0, 4.0 };
                Array.Sort(doubleKeys, doubleItems);
                return Mix(hash, Mix(HashArray(doubleKeys), HashArray(doubleItems)));
            }

            private static int Bit(int index, bool value) => value ? 1 << index : 0;

            private static int FoldedAssignability() =>
                Bit(0, typeof(object).IsAssignableFrom(typeof(IDisposable))) |
                Bit(1, typeof(IDisposable).IsAssignableFrom(typeof(object))) |
                Bit(2, typeof(IEnumerable<object>).IsAssignableFrom(typeof(List<string>))) |
                Bit(3, typeof(object[]).IsAssignableFrom(typeof(string[]))) |
                Bit(4, typeof(IList<object>).IsAssignableFrom(typeof(string[]))) |
                Bit(5, typeof(IEnumerable<uint>).IsAssignableFrom(typeof(int[]))) |
                Bit(6, typeof(uint[]).IsAssignableFrom(typeof(int[]))) |
                Bit(7, typeof(Plain[]).IsAssignableFrom(typeof(int[]))) |
                Bit(8, typeof(int).IsAssignableFrom(typeof(Plain))) |
                Bit(9, typeof(Enum).IsAssignableFrom(typeof(Plain))) |
                Bit(10, typeof(ValueType).IsAssignableFrom(typeof(int))) |
                Bit(11, typeof(IComparable).IsAssignableFrom(typeof(Legacy))) |
                Bit(12, typeof(IComparable<int>).IsAssignableFrom(typeof(int))) |
                Bit(13, typeof(IComparable<Plain>).IsAssignableFrom(typeof(Plain))) |
                Bit(14, typeof(Action<string>).IsAssignableFrom(typeof(Action<object>))) |
                Bit(15, typeof(Action<object>).IsAssignableFrom(typeof(Action<string>))) |
                Bit(16, typeof(IEquatable<string>).IsAssignableFrom(typeof(string))) |
                Bit(17, typeof(Array).IsAssignableFrom(typeof(int[]))) |
                Bit(18, typeof(ICollection).IsAssignableFrom(typeof(int[]))) |
                Bit(19, typeof(IEnumerable<int>).IsAssignableFrom(typeof(int[]))) |
                Bit(20, typeof(int[]).IsAssignableFrom(typeof(int[,]))) |
                Bit(21, typeof(IComparable<Point>).IsAssignableFrom(typeof(Point))) |
                Bit(22, typeof(IComparable<Legacy>).IsAssignableFrom(typeof(Legacy))) |
                Bit(23, typeof(string).IsAssignableFrom(typeof(string))) |
                Bit(24, typeof(IEnumerable<object>).IsAssignableFrom(typeof(IEnumerable<string>))) |
                Bit(25, typeof(IEnumerable<int>).IsAssignableFrom(typeof(IEnumerable<uint>))) |
                Bit(26, typeof(Func<object>).IsAssignableFrom(typeof(Func<string>))) |
                Bit(27, typeof(List<object>).IsAssignableFrom(typeof(List<string>))) |
                Bit(28, typeof(object).IsAssignableFrom(typeof(int))) |
                Bit(29, typeof(IComparable<Shade>).IsAssignableFrom(typeof(Shade))) |
                Bit(30, typeof(Shade[]).IsAssignableFrom(typeof(short[])));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool From(Type target, Type candidate) => target.IsAssignableFrom(candidate);

            private static int DynamicAssignability() =>
                Bit(0, From(typeof(object), typeof(IDisposable))) |
                Bit(1, From(typeof(IDisposable), typeof(object))) |
                Bit(2, From(typeof(IEnumerable<object>), typeof(List<string>))) |
                Bit(3, From(typeof(object[]), typeof(string[]))) |
                Bit(4, From(typeof(IList<object>), typeof(string[]))) |
                Bit(5, From(typeof(IEnumerable<uint>), typeof(int[]))) |
                Bit(6, From(typeof(uint[]), typeof(int[]))) |
                Bit(7, From(typeof(Plain[]), typeof(int[]))) |
                Bit(8, From(typeof(int), typeof(Plain))) |
                Bit(9, From(typeof(Enum), typeof(Plain))) |
                Bit(10, From(typeof(ValueType), typeof(int))) |
                Bit(11, From(typeof(IComparable), typeof(Legacy))) |
                Bit(12, From(typeof(IComparable<int>), typeof(int))) |
                Bit(13, From(typeof(IComparable<Plain>), typeof(Plain))) |
                Bit(14, From(typeof(Action<string>), typeof(Action<object>))) |
                Bit(15, From(typeof(Action<object>), typeof(Action<string>))) |
                Bit(16, From(typeof(IEquatable<string>), typeof(string))) |
                Bit(17, From(typeof(Array), typeof(int[]))) |
                Bit(18, From(typeof(ICollection), typeof(int[]))) |
                Bit(19, From(typeof(IEnumerable<int>), typeof(int[]))) |
                Bit(20, From(typeof(int[]), typeof(int[,]))) |
                Bit(21, From(typeof(IComparable<Point>), typeof(Point))) |
                Bit(22, From(typeof(IComparable<Legacy>), typeof(Legacy))) |
                Bit(23, From(typeof(string), typeof(string))) |
                Bit(24, From(typeof(IEnumerable<object>), typeof(IEnumerable<string>))) |
                Bit(25, From(typeof(IEnumerable<int>), typeof(IEnumerable<uint>))) |
                Bit(26, From(typeof(Func<object>), typeof(Func<string>))) |
                Bit(27, From(typeof(List<object>), typeof(List<string>))) |
                Bit(28, From(typeof(object), typeof(int))) |
                Bit(29, From(typeof(IComparable<Shade>), typeof(Shade))) |
                Bit(30, From(typeof(Shade[]), typeof(short[])));

            private static int FoldedAssignableTo() =>
                Bit(0, typeof(List<string>).IsAssignableTo(typeof(IEnumerable<object>))) |
                Bit(1, typeof(object).IsAssignableTo(typeof(IDisposable))) |
                Bit(2, typeof(int[]).IsAssignableTo(typeof(IList<int>))) |
                Bit(3, typeof(Point).IsAssignableTo(typeof(IComparable<Point>))) |
                Bit(4, typeof(Legacy).IsAssignableTo(typeof(IComparable))) |
                Bit(5, typeof(Shade).IsAssignableTo(typeof(Enum))) |
                Bit(6, typeof(Action<object>).IsAssignableTo(typeof(Action<string>))) |
                Bit(7, typeof(string[]).IsAssignableTo(typeof(IReadOnlyList<object>)));

            private static int FoldedNullableAssignability() =>
                Bit(0, typeof(int?).IsAssignableFrom(typeof(int))) |
                Bit(1, typeof(int?).IsAssignableFrom(typeof(int?))) |
                Bit(2, typeof(int?).IsAssignableFrom(typeof(long))) |
                Bit(3, typeof(int?).IsAssignableFrom(typeof(Plain))) |
                Bit(4, typeof(Plain?).IsAssignableFrom(typeof(Plain))) |
                Bit(5, typeof(Point?).IsAssignableFrom(typeof(Point))) |
                Bit(6, typeof(int?).IsAssignableFrom(typeof(object))) |
                Bit(7, typeof(int).IsAssignableFrom(typeof(int?))) |
                Bit(8, typeof(object).IsAssignableFrom(typeof(int?))) |
                Bit(9, typeof(ValueType).IsAssignableFrom(typeof(int?))) |
                Bit(10, typeof(IComparable<int>).IsAssignableFrom(typeof(int?))) |
                Bit(11, typeof(IComparable).IsAssignableFrom(typeof(int?))) |
                Bit(12, typeof(IComparable<Point>).IsAssignableFrom(typeof(Point?))) |
                Bit(13, typeof(IComparable<int?>).IsAssignableFrom(typeof(int?))) |
                Bit(14, typeof(IEquatable<int>).IsAssignableFrom(typeof(int?))) |
                Bit(15, typeof(long?).IsAssignableFrom(typeof(int?))) |
                Bit(16, typeof(Enum).IsAssignableFrom(typeof(Plain?))) |
                Bit(17, typeof(int?[]).IsAssignableFrom(typeof(int[]))) |
                Bit(18, typeof(object[]).IsAssignableFrom(typeof(int?[]))) |
                Bit(19, typeof(IEnumerable<int?>).IsAssignableFrom(typeof(int?[]))) |
                Bit(20, typeof(IEnumerable<int>).IsAssignableFrom(typeof(int?[])));

            private static int DynamicNullableAssignability() =>
                Bit(0, From(typeof(int?), typeof(int))) |
                Bit(1, From(typeof(int?), typeof(int?))) |
                Bit(2, From(typeof(int?), typeof(long))) |
                Bit(3, From(typeof(int?), typeof(Plain))) |
                Bit(4, From(typeof(Plain?), typeof(Plain))) |
                Bit(5, From(typeof(Point?), typeof(Point))) |
                Bit(6, From(typeof(int?), typeof(object))) |
                Bit(7, From(typeof(int), typeof(int?))) |
                Bit(8, From(typeof(object), typeof(int?))) |
                Bit(9, From(typeof(ValueType), typeof(int?))) |
                Bit(10, From(typeof(IComparable<int>), typeof(int?))) |
                Bit(11, From(typeof(IComparable), typeof(int?))) |
                Bit(12, From(typeof(IComparable<Point>), typeof(Point?))) |
                Bit(13, From(typeof(IComparable<int?>), typeof(int?))) |
                Bit(14, From(typeof(IEquatable<int>), typeof(int?))) |
                Bit(15, From(typeof(long?), typeof(int?))) |
                Bit(16, From(typeof(Enum), typeof(Plain?))) |
                Bit(17, From(typeof(int?[]), typeof(int[]))) |
                Bit(18, From(typeof(object[]), typeof(int?[]))) |
                Bit(19, From(typeof(IEnumerable<int?>), typeof(int?[]))) |
                Bit(20, From(typeof(IEnumerable<int>), typeof(int?[])));

            private static int FoldedNullableAssignableTo() =>
                Bit(0, typeof(int).IsAssignableTo(typeof(int?))) |
                Bit(1, typeof(int?).IsAssignableTo(typeof(int))) |
                Bit(2, typeof(int?).IsAssignableTo(typeof(object))) |
                Bit(3, typeof(Point?).IsAssignableTo(typeof(IComparable<Point>))) |
                Bit(4, typeof(Point).IsAssignableTo(typeof(Point?)));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Type Dyn(Type type) => type;

            // A Nullable<T>'s T shares the type table's slot with declaring and element types: in a program that reads
            // all three, a Nullable<T> still has neither.
            private static int RelatedTypes() =>
                Bit(0, Dyn(typeof(int?)).DeclaringType is null) |
                Bit(1, Dyn(typeof(int?)).GetElementType() is null) |
                Bit(2, Dyn(typeof(Outer.Inner)).DeclaringType == typeof(Outer)) |
                Bit(3, Dyn(typeof(int[])).GetElementType() == typeof(int)) |
                Bit(4, Dyn(typeof(Point?)).IsNested) |
                Bit(5, Dyn(typeof(int?)).IsAssignableFrom(Dyn(typeof(int)))) |
                Bit(6, Dyn(typeof(int?)).IsAssignableFrom(Dyn(typeof(long)))) |
                Bit(7, Dyn(typeof(Outer.Inner)).IsNested) |
                Bit(8, Dyn(typeof(Plain?)).IsAssignableFrom(Dyn(typeof(Plain))));

            private static int SortNullables()
            {
                var values = new int?[90];
                for (var index = 0; index < values.Length; index++)
                {
                    values[index] = index % 6 == 2 ? null : Next(40) - 20;
                }
                var copy = (int?[])values.Clone();
                Array.Sort(values);
                var hash = 17;
                foreach (var value in values)
                {
                    hash = Mix(hash, value ?? -1000);
                }
                hash = Mix(hash, Array.BinarySearch(values, (int?)null));
                hash = Mix(hash, Array.BinarySearch(values, 3) >= 0 ? 1 : 0);
                copy.AsSpan(5, 70).Sort();
                foreach (var value in copy)
                {
                    hash = Mix(hash, value ?? -1000);
                }
                var points = new List<Point?>();
                for (var index = 0; index < 60; index++)
                {
                    points.Add(index % 5 == 1 ? null : new Point(Next(6), Next(6)));
                }
                points.Sort();
                foreach (var point in points)
                {
                    hash = Mix(hash, point is { } some ? some.X * 10 + some.Y : -1);
                }
                hash = Mix(hash, points.BinarySearch(null));
                var keys = new double?[] { 2.5, null, double.NaN, -1.0, null, 0.0 };
                var items = new[] { 1, 2, 3, 4, 5, 6 };
                Array.Sort(keys, items);
                foreach (var item in items)
                {
                    hash = Mix(hash, item);
                }
                return hash;
            }

            private static int SortListsAndSpans()
            {
                var list = new List<Point>();
                for (var index = 0; index < 70; index++)
                {
                    list.Add(new Point(Next(9), Next(9)));
                }
                list.Sort();
                var hash = 17;
                foreach (var point in list)
                {
                    hash = Mix(hash, point.X * 10 + point.Y);
                }
                hash = Mix(hash, list.BinarySearch(new Point(4, 4)));
                var boxes = new Box?[40];
                for (var index = 0; index < boxes.Length; index++)
                {
                    boxes[index] = index % 7 == 3 ? null : new Box(Next(20));
                }
                var span = boxes.AsSpan();
                span.Sort();
                foreach (var box in boxes)
                {
                    hash = Mix(hash, box is null ? -1 : box.Value);
                }
                hash = Mix(hash, Array.BinarySearch(boxes, new Box(5)) >= 0 ? 1 : 0);
                var legacy = new List<Legacy> { new(3), new(1), new(2) };
                legacy.Sort();
                foreach (var item in legacy)
                {
                    hash = Mix(hash, item.Value);
                }
                return hash;
            }
        }
        """;
}
