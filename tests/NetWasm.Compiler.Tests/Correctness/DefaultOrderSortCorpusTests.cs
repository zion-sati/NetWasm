// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Sorts with comparisons and comparers that order as the element type's default comparer does, and with ones that
// only look alike, through every sort that asks RuntimeHelpers.IsDefaultOrder: span, list and array sorts with a
// Comparison<T>, a struct comparer, and a class comparer. The default-equivalent ones are CompareTo, Comparer<T>.Default,
// a ternary, early returns, a widening to long, and the subtraction byte, char and short compare by; the others are a
// subtraction of ints (which overflows at the ends), the reversed order, an unsigned view of signed values, a test of a
// value against a constant, a comparison that never answers zero, one that counts its calls, one that reads a captured
// value or its comparer's field, one that throws, and Comparer<T>.Create. Every element type the typed sort serves
// takes part, with the ends of its range and duplicates. Each case returns a hash of its result (with the call count
// where one is kept), or a code for the exception it threw.
public sealed class DefaultOrderSortCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void SortsWithDefaultEquivalentAndOtherComparisonsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "DefaultOrderSortCorpus",
            "NetWasm.Correctness.DefaultOrder",
            Source,
            [.. Enumerable.Range(0, 26)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });

    // Enums of every underlying type C# allows, sorted by their default comparer through span, array, range, list and
    // explicit Comparer<T>.Default sorts (as their underlying integer), and with a comparer of their own, as keys with
    // items, and searched after sorting (which keep the comparer); typeof(T).GetEnumUnderlyingType() itself; and the
    // values CompareTo and Comparer<T>.Default.Compare answer, which for an enum over a type of 16 bits or fewer is the
    // difference of the two values, as that type's CompareTo answers, with the enum's hash codes, equality and flags.
    // Then comparisons over enums that order as the default comparer does (CompareTo, Comparer<T>.Default, a ternary, a
    // cast to the underlying int, a struct comparer) and ones that do not (a cast of a uint enum to int, the reversed
    // order, one that counts its calls).
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void EnumSortsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "DefaultOrderEnumCorpus",
            "NetWasm.Correctness.DefaultOrderEnums",
            EnumSource,
            [.. Enumerable.Range(0, 35)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });

    // An enum's default sort reaches its underlying type's typed sort and no other underlying type's typed sort.
    [Theory]
    [InlineData("Small", "primitive:u1", FinalWasmOptimization.O0)]
    [InlineData("Small", "primitive:u1", FinalWasmOptimization.O1)]
    [InlineData("Small", "primitive:u1", FinalWasmOptimization.O3)]
    [InlineData("Signed", "primitive:i8", FinalWasmOptimization.Oz)]
    public void AnEnumSortReachesOnlyItsUnderlyingTypedSort(string element, string underlying, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("DefaultOrderEnumReach",
            EnumReachSource.Replace("ELEMENT", element, StringComparison.Ordinal));
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.DefaultOrderEnumReach.EntryPoint", "Run", [],
            Optimization: optimization));

        var typed = result.Program.ConstructedMethods.Values
            .Where(static constructed => constructed.Method.Definition.Name == "IntroSort")
            .Select(static constructed => constructed.Method.DeclaringType.CanonicalName)
            .Where(static name => name.StartsWith("[NetWasm.CoreLib]System.Collections.Generic.GenericArraySortHelper`1<",
                StringComparison.Ordinal))
            .ToArray();
        Assert.Equal(["[NetWasm.CoreLib]System.Collections.Generic.GenericArraySortHelper`1<" + underlying + ">"], typed);
    }

    // A default sort passes its helper no comparer, which the whole-program constant-argument reduction (O1 and above)
    // gives the helper, so the helper's sort through a comparison is not compiled; at O0 it is. Through an
    // inlined span.Sort() the null crosses a block in a local, and an enum's helper stores its comparer parameter
    // (comparer ??= Comparer<T>.Default) after it tests it.
    [Theory]
    [InlineData("int", "array.AsSpan().Sort();", FinalWasmOptimization.O0)]
    [InlineData("int", "array.AsSpan().Sort();", FinalWasmOptimization.O1)]
    [InlineData("int", "array.AsSpan().Sort();", FinalWasmOptimization.O3)]
    [InlineData("int", "array.AsSpan().Sort();", FinalWasmOptimization.Oz)]
    [InlineData("int", "Array.Sort(array);", FinalWasmOptimization.O3)]
    [InlineData("int", "Array.Sort(array);", FinalWasmOptimization.Oz)]
    [InlineData("int", "var list = new List<int>(array); list.Sort(); list.CopyTo(array);", FinalWasmOptimization.O3)]
    [InlineData("int", "var list = new List<int>(array); list.Sort(); list.CopyTo(array);", FinalWasmOptimization.Oz)]
    [InlineData("Small", "array.AsSpan().Sort();", FinalWasmOptimization.O0)]
    [InlineData("Small", "array.AsSpan().Sort();", FinalWasmOptimization.O1)]
    [InlineData("Small", "array.AsSpan().Sort();", FinalWasmOptimization.O3)]
    [InlineData("Small", "array.AsSpan().Sort();", FinalWasmOptimization.Oz)]
    public void ADefaultSortCompilesNoComparisonSort(string element, string sort, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("DefaultOrderDefaultSort", DefaultSortSource
            .Replace("ELEMENT", element, StringComparison.Ordinal).Replace("SORT", sort, StringComparison.Ordinal));
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.DefaultOrderDefaultSort.EntryPoint", "Run", [],
            Optimization: optimization));

        Assert.True(Reaches(result, "GenericArraySortHelper`1<"));
        Assert.Equal(optimization == FinalWasmOptimization.O0, Reaches(result, "ArraySortHelper`1<"));
    }

    // Sorting elements that are no enum reaches none of the enum sort: no underlying-type test, no sort as another
    // type, and only the int keys' typed sort.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ASortOfNoEnumReachesNoEnumSort(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("DefaultOrderNoEnum", NoEnumSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.DefaultOrderNoEnum.EntryPoint", "Run", [],
            Optimization: optimization));

        var reached = result.Program.ConstructedMethods.Values.Select(static constructed => constructed.Method).ToArray();
        Assert.DoesNotContain(reached, static method =>
            method.Definition.Name is "SortAs" or "SortEnum" or "GetEnumUnderlyingType" or "GetUnderlyingType");
        Assert.Equal(["[NetWasm.CoreLib]System.Collections.Generic.GenericArraySortHelper`1<primitive:i4>"], reached
            .Where(static method => method.Definition.Name == "IntroSort")
            .Select(static method => method.DeclaringType.CanonicalName)
            .Where(static name => name.StartsWith("[NetWasm.CoreLib]System.Collections.Generic.GenericArraySortHelper`1<",
                StringComparison.Ordinal))
            .Distinct());
    }

    // Which sort each funnel reaches for one call: T's typed sort where the comparison orders as the default does (at
    // the levels that make known-argument copies), the comparison's own sort otherwise, and never the typed sort for a
    // comparison it cannot answer for, so that sort costs nothing there.
    [Theory]
    [InlineData("span.Sort(static (x, y) => x.CompareTo(y));", FinalWasmOptimization.O3, true)]
    [InlineData("span.Sort(static (x, y) => x.CompareTo(y));", FinalWasmOptimization.Oz, true)]
    [InlineData("span.Sort(static (x, y) => x.CompareTo(y));", FinalWasmOptimization.O0, false)]
    [InlineData("span.Sort(static (x, y) => y.CompareTo(x));", FinalWasmOptimization.O3, false)]
    [InlineData("span.Sort(static (x, y) => x - y);", FinalWasmOptimization.O3, false)]
    [InlineData("span.Sort(new IntCompareTo());", FinalWasmOptimization.O3, true)]
    [InlineData("span.Sort(new IntCompareTo());", FinalWasmOptimization.O0, false)]
    [InlineData("span.Sort(new IntDescending());", FinalWasmOptimization.O3, false)]
    [InlineData("list.Sort(static (x, y) => Comparer<int>.Default.Compare(x, y));", FinalWasmOptimization.O3, true)]
    [InlineData("Array.Sort(array, static (x, y) => x < y ? -1 : x > y ? 1 : 0);", FinalWasmOptimization.O3, true)]
    public void EachSortReachesTheTypedSortOnlyForADefaultOrder(string sort, FinalWasmOptimization optimization, bool typed)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("DefaultOrderReach", ReachSource.Replace("SORT;", sort, StringComparison.Ordinal));
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.DefaultOrderReach.EntryPoint", "Run", [],
            Optimization: optimization));

        Assert.Equal(typed, Reaches(result, "GenericArraySortHelper`1<"));
        Assert.Equal(!typed, Reaches(result, "ArraySortHelper`1<") || Reaches(result, "ArraySortHelperForTComparer`2<"));
    }

    // Every integer type, char and enums over integers: a CompareTo lambda, a ternary, a CompareTo struct comparer and a
    // Comparer<T>.Default.Compare lambda all sort as Sort() does.
    [Theory]
    [InlineData("sbyte")]
    [InlineData("byte")]
    [InlineData("short")]
    [InlineData("ushort")]
    [InlineData("char")]
    [InlineData("int")]
    [InlineData("uint")]
    [InlineData("long")]
    [InlineData("ulong")]
    [InlineData("nint")]
    [InlineData("nuint")]
    [InlineData("ByteEnum")]
    [InlineData("ShortEnum")]
    [InlineData("IntEnum")]
    [InlineData("ULongEnum")]
    public void EachIntegerElementReachesTheTypedSort(string element)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("DefaultOrderElements",
            ElementSource.Replace("ELEMENT", element, StringComparison.Ordinal));
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.DefaultOrderElements.EntryPoint", "Run", [],
            Optimization: FinalWasmOptimization.O3));

        Assert.True(Reaches(result, "GenericArraySortHelper`1<"));
        Assert.False(Reaches(result, "ArraySortHelper`1<") || Reaches(result, "ArraySortHelperForTComparer`2<"));
    }

    private static bool Reaches(CompilationResult result, string helper) =>
        result.Program.ConstructedMethods.Values.Any(constructed =>
            constructed.Method.Definition.Name == "IntroSort" &&
            constructed.Method.DeclaringType.CanonicalName.StartsWith(
                "[NetWasm.CoreLib]System.Collections.Generic." + helper, StringComparison.Ordinal));

    // The sorts' lengths depend on the input: at a known one the compiler keeps only the sort that length takes, which
    // for 17 keys or more is the SIMD sort alone.
    private const string EnumReachSource = """
        using System;

        namespace NetWasm.Correctness.DefaultOrderEnumReach;

        public enum Small : byte { A, B = 7, C = 200 }

        public enum Signed : long { A = long.MinValue, B = 0, C = 5 }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var array = new ELEMENT[16 + (input & 15)];
                for (var index = 0; index < array.Length; index++) array[index] = (ELEMENT)(byte)(input * 7919 + index * 104729);
                array.AsSpan().Sort();
                var hash = 17;
                foreach (var value in array) hash = unchecked(hash * 31 + value.GetHashCode());
                return hash;
            }
        }
        """;

    private const string EnumSource = """
        using System;
        using System.Collections.Generic;

        namespace NetWasm.Correctness.DefaultOrderEnums;

        public enum I32 { Min = int.MinValue, A = -5, B = 0, C = 3, Max = int.MaxValue }
        public enum U32 : uint { A = 0, B = 7, C = 0x80000000, Max = uint.MaxValue }
        public enum U8 : byte { A = 0, B = 1, C = 200, Max = 255 }
        public enum I8 : sbyte { Min = -128, A = -1, B = 0, Max = 127 }
        public enum I16 : short { Min = short.MinValue, A = -300, B = 0, Max = short.MaxValue }
        public enum U16 : ushort { A = 0, B = 40000, Max = ushort.MaxValue }
        public enum I64 : long { Min = long.MinValue, A = -1, B = 0, Max = long.MaxValue }
        public enum U64 : ulong { A = 0, B = 1UL << 63, Max = ulong.MaxValue }
        [Flags] public enum Access { None = 0, Read = 1, Write = 2, Execute = 4, All = Read | Write | Execute }

        public sealed class Descending : IComparer<I32>
        {
            public int Compare(I32 x, I32 y) => ((int)y).CompareTo((int)x);
        }

        public struct EnumOrder : IComparer<U16>
        {
            public int Compare(U16 x, U16 y) => x.CompareTo(y);
        }

        public static class EntryPoint
        {
            private static uint s_state = 0x2545F491U;
            private static int s_calls;

            private static long Next()
            {
                s_state ^= s_state << 13;
                s_state ^= s_state >> 17;
                s_state ^= s_state << 5;
                return (int)s_state;
            }

            // The ends of the range, zero, minus one and duplicates among noise; long enough to partition.
            private static T[] Values<T>(Func<long, T> make)
            {
                var values = new T[60];
                for (var index = 0; index < values.Length; index++)
                {
                    values[index] = make(index % 9 switch
                    {
                        0 => long.MinValue,
                        1 => long.MaxValue,
                        2 => 0,
                        3 => -1,
                        4 => 5,
                        _ => Next() * Next(),
                    });
                }
                return values;
            }

            private static int Hash<T>(IEnumerable<T> values, Func<T, long> key)
            {
                var hash = 17;
                foreach (var value in values) hash = unchecked(hash * 31 + (int)key(value) + (int)(key(value) >> 32) * 17);
                return hash;
            }

            // Each value against another, compared by the constrained call, the boxed one and the default comparer, and
            // its other answers as the underlying type gives them: hash codes, equality and flags.
            private static int Compared<T>(Func<long, T> make) where T : struct, Enum
            {
                var values = Values(make);
                var hash = 17;
                for (var index = 0; index < values.Length; index++)
                {
                    var value = values[index];
                    var other = values[(index * 7 + 3) % values.Length];
                    hash = unchecked(hash * 31 + value.CompareTo(other));
                    hash = unchecked(hash * 31 + ((IComparable)value).CompareTo(other));
                    hash = unchecked(hash * 31 + Comparer<T>.Default.Compare(value, other));
                    hash = unchecked(hash * 31 + value.GetHashCode());
                    hash = unchecked(hash * 31 + ((object)value).GetHashCode());
                    hash = unchecked(hash * 31 + EqualityComparer<T>.Default.GetHashCode(value));
                    hash = unchecked(hash * 31 + (value.Equals(other) ? 3 : 5) + (EqualityComparer<T>.Default.Equals(value, other) ? 7 : 11));
                    hash = unchecked(hash * 31 + (value.HasFlag(other) ? 13 : 19));
                }
                return hash;
            }

            private static int Sorted<T>(Func<long, T> make, Func<T, long> key)
            {
                var values = Values(make);
                values.AsSpan().Sort();
                return Hash(values, key);
            }

            public static int Run(int input)
            {
                try
                {
                    return Case(input);
                }
                catch (ArgumentException)
                {
                    return -2;
                }
            }

            private static int Case(int input)
            {
                switch (input)
                {
                    case 0: return Sorted(static value => (I32)value, static value => (long)value);
                    case 1: return Sorted(static value => (U32)value, static value => (long)value);
                    case 2: return Sorted(static value => (U8)value, static value => (long)value);
                    case 3: return Sorted(static value => (I8)value, static value => (long)value);
                    case 4: return Sorted(static value => (I16)value, static value => (long)value);
                    case 5: return Sorted(static value => (U16)value, static value => (long)value);
                    case 6: return Sorted(static value => (I64)value, static value => (long)value);
                    case 7: return Sorted(static value => (U64)value, static value => (long)value);
                    case 8:
                    {
                        var values = Values(static value => (I32)value);
                        Array.Sort(values);
                        return Hash(values, static value => (long)value);
                    }
                    case 9:
                    {
                        var values = new List<U64>(Values(static value => (U64)value));
                        values.Sort();
                        return Hash(values, static value => (long)value);
                    }
                    case 10:
                    {
                        var values = Values(static value => (I8)value);
                        Array.Sort(values, Comparer<I8>.Default);
                        return Hash(values, static value => (long)value);
                    }
                    case 11:
                    {
                        var values = Values(static value => (U16)value);
                        Array.Sort(values, 5, 30);
                        return Hash(values, static value => (long)value);
                    }
                    case 12:
                    {
                        var values = Values(static value => (I32)value);
                        Array.Sort(values, new Descending());
                        return Hash(values, static value => (long)value);
                    }
                    case 13:
                    {
                        var keys = Values(static value => (I16)value);
                        var items = new int[keys.Length];
                        for (var index = 0; index < items.Length; index++) items[index] = index;
                        Array.Sort(keys, items);
                        return Hash(keys, static value => (long)value) ^ Hash(items, static value => value);
                    }
                    case 14:
                        return (typeof(U8).GetEnumUnderlyingType() == typeof(byte) ? 1 : 0) |
                            (typeof(I64).GetEnumUnderlyingType() == typeof(long) ? 2 : 0) |
                            (Enum.GetUnderlyingType(typeof(U16)) == typeof(ushort) ? 4 : 0) |
                            (typeof(I32).GetEnumUnderlyingType() == typeof(uint) ? 8 : 0) |
                            (Enum.GetUnderlyingType(typeof(Access)) == typeof(int) ? 16 : 0);
                    case 15:
                        return typeof(int).GetEnumUnderlyingType() == typeof(int) ? 1 : 0;
                    case 16:
                    {
                        var values = new List<I32>(Values(static value => (I32)value));
                        values.Sort(Comparer<I32>.Default);
                        return Hash(values, static value => (long)value);
                    }
                    case 17:
                    {
                        var values = Values(static value => (U32)value);
                        Array.Sort(values);
                        return Array.BinarySearch(values, U32.B) ^ (Array.BinarySearch(values, (U32)12345) << 8);
                    }
                    case 18:
                        return Sorted(static value => (Access)(value & 7), static value => (long)value);
                    case 19: return Compared(static value => (U8)value);
                    case 20: return Compared(static value => (I8)value);
                    case 21: return Compared(static value => (I16)value);
                    case 22: return Compared(static value => (U16)value);
                    case 23: return Compared(static value => (I32)value);
                    case 24: return Compared(static value => (U32)value);
                    case 25: return Compared(static value => (I64)value);
                    case 26: return Compared(static value => (U64)value);
                    case 27:
                    {
                        var values = new List<U8>(Values(static value => (U8)value));
                        values.Sort(static (x, y) => x.CompareTo(y));
                        return Hash(values, static value => (long)value);
                    }
                    case 28:
                    {
                        var values = Values(static value => (I64)value);
                        values.AsSpan().Sort(static (x, y) => Comparer<I64>.Default.Compare(x, y));
                        return Hash(values, static value => (long)value);
                    }
                    case 29:
                    {
                        var values = Values(static value => (U32)value);
                        values.AsSpan().Sort(static (x, y) => x < y ? -1 : x > y ? 1 : 0);
                        return Hash(values, static value => (long)value);
                    }
                    case 30:
                    {
                        var values = Values(static value => (U32)value);
                        values.AsSpan().Sort(static (x, y) => ((int)x).CompareTo((int)y));
                        return Hash(values, static value => (long)value);
                    }
                    case 31:
                    {
                        var values = Values(static value => (I32)value);
                        values.AsSpan().Sort(static (x, y) => ((int)x).CompareTo((int)y));
                        return Hash(values, static value => (long)value);
                    }
                    case 32:
                    {
                        var values = Values(static value => (I16)value);
                        Array.Sort(values, static (x, y) => y.CompareTo(x));
                        return Hash(values, static value => (long)value);
                    }
                    case 33:
                    {
                        var values = Values(static value => (U16)value);
                        values.AsSpan().Sort(new EnumOrder());
                        return Hash(values, static value => (long)value);
                    }
                    default:
                    {
                        s_calls = 0;
                        var values = Values(static value => (I8)value);
                        values.AsSpan().Sort(static (x, y) =>
                        {
                            s_calls++;
                            return x.CompareTo(y);
                        });
                        return Hash(values, static value => (long)value) ^ s_calls;
                    }
                }
            }

            public static int Trace() => 0;
        }
        """;

    private const string DefaultSortSource = """
        using System;
        using System.Collections.Generic;

        namespace NetWasm.Correctness.DefaultOrderDefaultSort;

        public enum Small : byte { }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var array = new ELEMENT[16 + (input & 15)];
                for (var index = 0; index < array.Length; index++) array[index] = unchecked((ELEMENT)(input * 7919 + index * 104729));
                SORT
                var hash = 17;
                foreach (var value in array) hash = unchecked(hash * 31 + value.GetHashCode());
                return hash;
            }
        }
        """;

    private const string NoEnumSource = """
        using System;
        using System.Collections.Generic;

        namespace NetWasm.Correctness.DefaultOrderNoEnum;

        public struct Point
        {
            public int X;
        }

        public sealed class ByX : IComparer<Point>
        {
            public int Compare(Point a, Point b) => a.X.CompareTo(b.X);
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var points = new Point[20];
                var values = new int[20];
                for (var index = 0; index < points.Length; index++)
                {
                    points[index].X = unchecked(input * 7919 + index * 104729);
                    values[index] = unchecked(input * 104729 + index * 7919);
                }
                Array.Sort(points, new ByX());
                points.AsSpan().Sort(static (a, b) => b.X.CompareTo(a.X));
                values.AsSpan().Sort();
                var list = new List<int>(values);
                list.Sort(static (a, b) => b.CompareTo(a));
                var hash = 17;
                foreach (var point in points) hash = unchecked(hash * 31 + point.X);
                foreach (var value in list) hash = unchecked(hash * 31 + value);
                return hash;
            }
        }
        """;

    private const string ElementSource = """
        using System;
        using System.Collections.Generic;

        namespace NetWasm.Correctness.DefaultOrderElements;

        public enum ByteEnum : byte { }
        public enum ShortEnum : short { }
        public enum IntEnum { }
        public enum ULongEnum : ulong { }

        public struct ElementCompareTo : IComparer<ELEMENT>
        {
            public int Compare(ELEMENT x, ELEMENT y) => x.CompareTo(y);
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var array = new ELEMENT[16 + (input & 15)];
                for (var index = 0; index < array.Length; index++) array[index] = unchecked((ELEMENT)(input * 7919 + index * 104729));
                var list = new List<ELEMENT>(array);
                array.AsSpan().Sort(static (x, y) => x.CompareTo(y));
                list.Sort(static (x, y) => x < y ? -1 : x > y ? 1 : 0);
                array.AsSpan().Sort(new ElementCompareTo());
                list.Sort(static (x, y) => Comparer<ELEMENT>.Default.Compare(x, y));
                var hash = 17;
                foreach (var value in array) hash = unchecked(hash * 31 + value.GetHashCode());
                foreach (var value in list) hash = unchecked(hash * 31 + value.GetHashCode());
                return hash;
            }
        }
        """;

    private const string ReachSource = """
        using System;
        using System.Collections.Generic;

        namespace NetWasm.Correctness.DefaultOrderReach;

        public struct IntCompareTo : IComparer<int>
        {
            public int Compare(int x, int y) => x.CompareTo(y);
        }

        public struct IntDescending : IComparer<int>
        {
            public int Compare(int x, int y) => y.CompareTo(x);
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                int[] values = [input, 3, -1, 7, input * 5, 2, 0, 9, -4, 6, 1, 8, 5, 11, -9, 13, 4, 12, 10, -2];
                var array = values[(input & 7)..];
                var list = new List<int>(array);
                var span = array.AsSpan();
                SORT;
                var hash = 17;
                foreach (var value in array) hash = unchecked(hash * 31 + value);
                foreach (var value in list) hash = unchecked(hash * 31 + value);
                return hash;
            }
        }
        """;

    internal const string Source = """
        using System;
        using System.Collections.Generic;

        namespace NetWasm.Correctness.DefaultOrder;

        public struct IntCompareTo : IComparer<int>
        {
            public int Compare(int x, int y) => x.CompareTo(y);
        }

        public struct IntDescending : IComparer<int>
        {
            public int Compare(int x, int y) => y.CompareTo(x);
        }

        public struct IntTernary : IComparer<int>
        {
            public int Compare(int x, int y) => x < y ? -1 : x > y ? 1 : 0;
        }

        public struct OffsetComparer : IComparer<int>
        {
            public int Offset;
            public int Compare(int x, int y) => unchecked(x + Offset).CompareTo(unchecked(y + Offset));
        }

        public struct LongCompareTo : IComparer<long>
        {
            public int Compare(long x, long y) => x.CompareTo(y);
        }

        public struct CharCompareTo : IComparer<char>
        {
            public int Compare(char x, char y) => x.CompareTo(y);
        }

        public sealed class IntComparerClass : IComparer<int>
        {
            public int Compare(int x, int y) => x.CompareTo(y);
        }

        public class OpenComparer : IComparer<int>
        {
            public virtual int Compare(int x, int y) => x.CompareTo(y);
        }

        public sealed class ReversedOpen : OpenComparer
        {
            public override int Compare(int x, int y) => y.CompareTo(x);
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                try
                {
                    return Case(input);
                }
                catch (InvalidOperationException exception) when (exception.InnerException is FormatException)
                {
                    return -2;
                }
                catch (InvalidOperationException)
                {
                    return -3;
                }
                catch (ArgumentException)
                {
                    return -4;
                }
            }

            public static int Trace() => 0;

            private static uint s_state = 0x2545F491U;
            private static int s_calls;

            private static int Case(int input) => input switch
            {
                0 => SortInts(static (x, y) => x.CompareTo(y)),
                1 => SortInts(static (x, y) => Comparer<int>.Default.Compare(x, y)),
                2 => SortInts(static (x, y) => x < y ? -1 : x > y ? 1 : 0),
                3 => SortInts(CompareEarly),
                4 => SortInts(static (x, y) => unchecked(x - y)),
                5 => SortInts(static (x, y) => y.CompareTo(x)),
                6 => SortInts(static (x, y) => ((uint)x).CompareTo((uint)y)),
                7 => SortInts(static (x, y) => x < 5 ? -1 : x.CompareTo(y)),
                8 => SortInts(static (x, y) => x < y ? -1 : 1),
                9 => SortInts(static (x, y) => { s_calls++; return x.CompareTo(y); }) + s_calls * 7,
                10 => Captured(input),
                11 => SortInts(new IntCompareTo()),
                12 => SortInts(new IntDescending()),
                13 => SortInts(new IntTernary()),
                14 => SortInts(new OffsetComparer { Offset = int.MaxValue }),
                15 => ClassComparers(),
                16 => OpenComparers(),
                17 => ListsAndArrays(),
                18 => NarrowTypes(),
                19 => WideTypes(),
                20 => Widened(),
                21 => Differences(),
                22 => Booleans(),
                23 => SortInts(static (x, y) => x == 7 ? throw new FormatException() : x.CompareTo(y)),
                24 => Created(),
                25 => StructComparersOfOtherTypes(),
                _ => -1,
            };

            private static int CompareEarly(int x, int y)
            {
                if (x < y) return -1;
                if (x > y) return 1;
                return 0;
            }

            private static int Next()
            {
                s_state ^= s_state << 13;
                s_state ^= s_state >> 17;
                s_state ^= s_state << 5;
                return (int)s_state;
            }

            // The ends of the int range, zero, minus one, duplicates and noise; long enough to partition.
            private static int[] Ints(int length = 150)
            {
                var values = new int[length];
                for (var index = 0; index < values.Length; index++)
                {
                    values[index] = (index % 11) switch
                    {
                        0 => int.MinValue,
                        1 => int.MaxValue,
                        2 => 0,
                        3 => -1,
                        4 or 5 => index % 7,
                        _ => Next(),
                    };
                }
                return values;
            }

            private static int Mix(int hash, long value) => unchecked(hash * 31 + (int)value + (int)(value >> 32) * 17);

            private static int Hash(ReadOnlySpan<int> values)
            {
                var hash = 17;
                foreach (var value in values) hash = Mix(hash, value);
                return hash;
            }

            private static int SortInts(Comparison<int> comparison)
            {
                var values = Ints();
                values.AsSpan().Sort(comparison);
                var small = Ints(9);
                small.AsSpan().Sort(comparison);
                return Mix(Hash(values), Hash(small));
            }

            private static int SortInts<TComparer>(TComparer comparer) where TComparer : IComparer<int>
            {
                var values = Ints();
                values.AsSpan().Sort(comparer);
                return Hash(values);
            }

            private static int Captured(int input)
            {
                var sign = input > 100 ? -1 : 1;
                return SortInts((x, y) => sign * x.CompareTo(y));
            }

            private static int ClassComparers()
            {
                var list = new List<int>(Ints());
                list.Sort(new IntComparerClass());
                var array = Ints();
                Array.Sort(array, new IntComparerClass());
                var defaulted = new List<int>(Ints());
                defaulted.Sort(Comparer<int>.Default);
                return Mix(Mix(Hash(list.ToArray()), Hash(array)), Hash(defaulted.ToArray()));
            }

            private static int OpenComparers()
            {
                var list = new List<int>(Ints());
                list.Sort(new ReversedOpen());
                var array = Ints();
                Array.Sort(array, (IComparer<int>)new OpenComparer());
                return Mix(Hash(list.ToArray()), Hash(array));
            }

            private static int ListsAndArrays()
            {
                var list = new List<int>(Ints());
                list.Sort(static (x, y) => x.CompareTo(y));
                var array = Ints();
                Array.Sort(array, static (x, y) => x.CompareTo(y));
                var reversed = Ints();
                Array.Sort(reversed, static (x, y) => y.CompareTo(x));
                return Mix(Mix(Hash(list.ToArray()), Hash(array)), Hash(reversed));
            }

            private static int Sorted<T>(Comparison<T> comparison, Func<int, T> make, Func<T, long> key)
            {
                var source = Ints();
                var values = new T[source.Length];
                for (var index = 0; index < source.Length; index++) values[index] = make(source[index]);
                values.AsSpan().Sort(comparison);
                var hash = 17;
                foreach (var value in values) hash = Mix(hash, key(value));
                return hash;
            }

            private static int NarrowTypes() =>
                Mix(Mix(Mix(Mix(
                    Sorted<byte>(static (x, y) => x.CompareTo(y), static value => (byte)value, static value => value),
                    Sorted<sbyte>(static (x, y) => x.CompareTo(y), static value => (sbyte)value, static value => value)),
                    Sorted<short>(static (x, y) => x.CompareTo(y), static value => (short)value, static value => value)),
                    Sorted<ushort>(static (x, y) => x.CompareTo(y), static value => (ushort)value, static value => value)),
                    Sorted<char>(static (x, y) => x.CompareTo(y), static value => (char)value, static value => value));

            private static int WideTypes() =>
                Mix(Mix(Mix(Mix(
                    Sorted<uint>(static (x, y) => x.CompareTo(y), static value => (uint)value, static value => value),
                    Sorted<long>(static (x, y) => x.CompareTo(y), static value => (long)value * 0x10001, static value => value)),
                    Sorted<ulong>(static (x, y) => x.CompareTo(y), static value => (ulong)(long)value, static value => (long)value)),
                    Sorted<nint>(static (x, y) => x.CompareTo(y), static value => value, static value => value)),
                    Sorted<nuint>(static (x, y) => x.CompareTo(y), static value => (nuint)(uint)value, static value => (long)value));

            // Sign extension keeps the order; zero extension of a signed value puts the negatives last.
            private static int Widened() =>
                Mix(SortInts(static (x, y) => ((long)x).CompareTo((long)y)),
                    SortInts(static (x, y) => ((long)(uint)x).CompareTo((long)(uint)y)));

            private static int Differences() =>
                Mix(Mix(Mix(
                    Sorted<byte>(static (x, y) => x - y, static value => (byte)value, static value => value),
                    Sorted<short>(static (x, y) => x - y, static value => (short)value, static value => value)),
                    Sorted<char>(static (x, y) => x - y, static value => (char)value, static value => value)),
                    Sorted<char>(static (x, y) => -(y - x), static value => (char)value, static value => value));

            private static int Booleans() =>
                Sorted<bool>(static (x, y) => x.CompareTo(y), static value => (value & 4) != 0, static value => value ? 1 : 0);

            private static int Created()
            {
                var list = new List<int>(Ints());
                list.Sort(Comparer<int>.Create(static (x, y) => x.CompareTo(y)));
                return Hash(list.ToArray());
            }

            private static int StructComparersOfOtherTypes()
            {
                var longs = new long[60];
                var chars = new char[60];
                for (var index = 0; index < longs.Length; index++)
                {
                    longs[index] = index % 5 == 0 ? long.MinValue : (long)Next() * Next();
                    chars[index] = (char)Next();
                }
                longs.AsSpan().Sort(new LongCompareTo());
                chars.AsSpan().Sort(new CharCompareTo());
                var hash = 17;
                foreach (var value in longs) hash = Mix(hash, value);
                foreach (var value in chars) hash = Mix(hash, value);
                return hash;
            }
        }
        """;
}
