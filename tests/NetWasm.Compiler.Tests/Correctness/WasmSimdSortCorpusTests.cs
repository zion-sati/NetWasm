// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// The default sort of 16-, 32- and 64-bit integer keys, which the Wasm SIMD sort serves from 17 keys (sampling for keys
// in order from 1024), against desktop .NET: every key type it serves (int, uint, short, ushort, char, long, ulong,
// nint, nuint and enums over them) and one it leaves to the port (byte), on each input shape its routing tells apart
// (random, sorted, reversed, nearly sorted either way, few distinct keys, all equal, organ pipe, sawtooth, the ends of
// the range, one key out of place at either end), at lengths on both sides of both thresholds and between them,
// through span, array, range, list, comparer and default-order comparison
// sorts, and as keys with items, which keep the port. Each case returns a hash of its results.
public sealed class WasmSimdSortCorpusTests(CorrectnessTestRunner runner)
{
    private const int Entries = 7;

    private const int ElementTypes = 15;

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void SimdSortsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "WasmSimdSortCorpus",
            "NetWasm.Correctness.WasmSimdSort",
            Source,
            [.. Enumerable.Range(0, Entries * ElementTypes)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });

    // A default sort of other keys reaches none of the SIMD sort, and a sort of 32-bit keys none of the 16-bit keys'
    // lanes, whose pack table is 4 KB.
    [Theory]
    [InlineData("byte", FinalWasmOptimization.O0, "")]
    [InlineData("byte", FinalWasmOptimization.O3, "")]
    [InlineData("sbyte", FinalWasmOptimization.Oz, "")]
    [InlineData("double", FinalWasmOptimization.O3, "")]
    [InlineData("string", FinalWasmOptimization.O3, "")]
    [InlineData("int", FinalWasmOptimization.O0, "Int32Keys")]
    [InlineData("int", FinalWasmOptimization.O1, "Int32Keys")]
    [InlineData("int", FinalWasmOptimization.O3, "Int32Keys")]
    [InlineData("int", FinalWasmOptimization.Oz, "Int32Keys")]
    [InlineData("uint", FinalWasmOptimization.O3, "UInt32Keys")]
    [InlineData("short", FinalWasmOptimization.O3, "Int16Keys")]
    [InlineData("char", FinalWasmOptimization.O3, "UInt16Keys")]
    [InlineData("ushort", FinalWasmOptimization.Oz, "UInt16Keys")]
    [InlineData("long", FinalWasmOptimization.O0, "Int64Keys")]
    [InlineData("long", FinalWasmOptimization.O3, "Int64Keys")]
    [InlineData("ulong", FinalWasmOptimization.Oz, "UInt64Keys")]
    public void EachKeyTypeReachesOnlyItsOwnLanes(string element, FinalWasmOptimization optimization, string lanes)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("WasmSimdSortReach", ReachSource
            .Replace("ELEMENT", element, StringComparison.Ordinal)
            .Replace("MAKE", element == "string" ? "value.ToString()" : $"({element})value", StringComparison.Ordinal));
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.WasmSimdSortReach.EntryPoint", "Run", [],
            Optimization: optimization));

        var sorts = result.Program.ConstructedMethods.Values
            .Select(static constructed => constructed.Method)
            .Where(static method => method.DeclaringType.CanonicalName.Contains(
                "System.Collections.Generic.WasmSimdSort", StringComparison.Ordinal))
            .ToArray();
        var reached = sorts
            .SelectMany(static method => method.MethodArguments.Append(method.DeclaringType))
            .Select(static type => type.FullName ?? "")
            .Where(static name => name.EndsWith("Keys", StringComparison.Ordinal))
            .Select(static name => name[(name.LastIndexOfAny(['.', '+', '/']) + 1)..])
            .Distinct()
            .ToArray();
        Assert.Equal(lanes.Length == 0 ? [] : [lanes], reached);
        Assert.Equal(lanes.Length != 0, sorts.Any(static method => method.Definition.Name == "Partition"));
    }

    // Keys with items keep the port, which places the items of equal keys as desktop .NET does. (Below O2 the sort
    // keeps its arm for no items, which sorts the keys alone.)
    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void KeysWithItemsReachNoSimdSort(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("WasmSimdSortItems", ItemsSource);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.WasmSimdSortItems.EntryPoint", "Run", [],
            Optimization: optimization));

        Assert.DoesNotContain(result.Program.ConstructedMethods.Values, static constructed =>
            constructed.Method.DeclaringType.CanonicalName.Contains("WasmSimdSort", StringComparison.Ordinal));
    }

    private const string ReachSource = """
        using System;

        namespace NetWasm.Correctness.WasmSimdSortReach;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var array = new ELEMENT[2000];
                for (var index = 0; index < array.Length; index++)
                {
                    var value = (input * 7919 + index * 104729) & 0x7FFF;
                    array[index] = MAKE;
                }
                array.AsSpan().Sort();
                return array[0].GetHashCode() ^ array[^1].GetHashCode();
            }
        }
        """;

    private const string ItemsSource = """
        using System;

        namespace NetWasm.Correctness.WasmSimdSortItems;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var keys = new int[2000];
                var items = new int[keys.Length];
                for (var index = 0; index < keys.Length; index++)
                {
                    keys[index] = (input * 7919 + index * 104729) & 63;
                    items[index] = index;
                }
                Array.Sort(keys, items);
                var hash = 17;
                foreach (var item in items) hash = unchecked(hash * 31 + item);
                return hash;
            }
        }
        """;

    private const string Source = """
        using System;
        using System.Collections.Generic;

        namespace NetWasm.Correctness.WasmSimdSort;

        public enum I32 { Min = int.MinValue, Zero = 0, Max = int.MaxValue }
        public enum U32 : uint { Zero = 0, Max = uint.MaxValue }
        public enum I16 : short { Min = short.MinValue, Zero = 0, Max = short.MaxValue }
        public enum U16 : ushort { Zero = 0, Max = ushort.MaxValue }
        public enum I64 : long { Min = long.MinValue, Zero = 0, Max = long.MaxValue }

        public static class EntryPoint
        {
            private const int Shapes = 13;

            private static readonly int[] s_lengths = [16, 17, 100, 1023, 1024, 1500];

            private static uint s_state;

            private static long Next()
            {
                s_state ^= s_state << 13;
                s_state ^= s_state >> 17;
                s_state ^= s_state << 5;
                return (int)s_state;
            }

            private static long Raw(int shape, int index, int length) => shape switch
            {
                0 => Next(),
                1 => index - length / 2,
                2 => length / 2 - index,
                3 => index % 97 == 5 ? Next() : index - length / 2,
                4 => index % 97 == 5 ? Next() : length / 2 - index,
                5 => Next() & 3,
                6 => 7,
                7 => index < length / 2 ? index : length - index,
                8 => index % 300,
                9 => (index % 5) switch { 0 => long.MinValue, 1 => long.MaxValue, 2 => 0, 3 => -1, _ => Next() },
                10 => index == length - 1 ? -length : index,
                11 => index == 0 ? length : -index,
                _ => (index / 10) - (index % 3 == 0 ? length : 0),
            };

            private static T[] Keys<T>(int shape, int length, Func<long, T> make)
            {
                s_state = 0x2545F491U + (uint)(shape * 977 + length);
                var keys = new T[length];
                for (var index = 0; index < length; index++) keys[index] = make(Raw(shape, index, length));
                return keys;
            }

            private static int Hash<T>(IEnumerable<T> values, Func<T, long> key)
            {
                var hash = 17;
                foreach (var value in values) hash = unchecked(hash * 31 + (int)key(value) + (int)(key(value) >> 32) * 17);
                return hash;
            }

            // Every shape at every length through one entry: a span, array, range, list, Comparer<T>.Default or
            // default-order comparison sort, or keys with items.
            private static int Sorted<T>(int entry, Func<long, T> make, Func<T, long> key)
            {
                var hash = 17;
                foreach (var length in s_lengths)
                {
                    for (var shape = 0; shape < Shapes; shape++)
                    {
                        var keys = Keys(shape, length, make);
                        switch (entry)
                        {
                            case 0:
                                keys.AsSpan().Sort();
                                break;
                            case 1:
                                Array.Sort(keys);
                                break;
                            case 2:
                                Array.Sort(keys, 7, keys.Length - 9);
                                break;
                            case 3:
                            {
                                var list = new List<T>(keys);
                                list.Sort();
                                list.CopyTo(keys);
                                break;
                            }
                            case 4:
                                Array.Sort(keys, Comparer<T>.Default);
                                break;
                            case 5:
                                keys.AsSpan().Sort(static (x, y) => Comparer<T>.Default.Compare(x, y));
                                break;
                            default:
                            {
                                var items = new int[keys.Length];
                                for (var index = 0; index < items.Length; index++) items[index] = index;
                                Array.Sort(keys, items);
                                hash = unchecked(hash * 31 + Hash(items, static item => item));
                                break;
                            }
                        }
                        hash = unchecked(hash * 31 + Hash(keys, key));
                    }
                }
                return hash;
            }

            public static int Run(int input)
            {
                var entry = input % 7;
                return (input / 7) switch
                {
                    0 => Sorted(entry, static value => (int)value, static value => value),
                    1 => Sorted(entry, static value => (uint)value, static value => value),
                    2 => Sorted(entry, static value => (short)value, static value => value),
                    3 => Sorted(entry, static value => (ushort)value, static value => value),
                    4 => Sorted(entry, static value => (char)value, static value => value),
                    5 => Sorted(entry, static value => (nint)(int)value, static value => value),
                    6 => Sorted(entry, static value => (nuint)(uint)value, static value => (long)value),
                    7 => Sorted(entry, static value => (I32)value, static value => (long)value),
                    8 => Sorted(entry, static value => (U32)value, static value => (long)value),
                    9 => Sorted(entry, static value => (I16)value, static value => (long)value),
                    10 => Sorted(entry, static value => (U16)value, static value => (long)value),
                    11 => Sorted(entry, static value => value, static value => value),
                    12 => Sorted(entry, static value => (ulong)value, static value => (long)value),
                    13 => Sorted(entry, static value => (I64)value, static value => (long)value),
                    _ => Sorted(entry, static value => (byte)value, static value => value),
                };
            }

            public static int Trace() => 0;
        }
        """;
}
