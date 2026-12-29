// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// The hash collections' struct enumerators loop inside MoveNext, past the entries a removal frees. At Oz and O3 a MoveNext
// whose result is the foreach's condition inlines into the loop all the same, and the enumerator's fields stay in
// locals: Dictionary<TKey, TValue>'s holds its current pair as a key and a value for that. A change during the walk still
// ends it with InvalidOperationException, the non-generic enumerator still yields DictionaryEntry values, and a struct's
// method with a loop that a loop calls for another purpose stays a call.
public sealed class HashCollectionForeachInliningCompilationTests
{
    private const string EnumeratorCall = @"call \$[^\n]*(HashSet`1|Dictionary`2|KeyCollection|ValueCollection)\+Enumerator[^\n]*";

    private const string Source = """
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        public static class Walks
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int SetSum(HashSet<int> values)
            {
                var checksum = 0;
                foreach (var value in values)
                {
                    checksum = checksum * 31 + value;
                }
                return checksum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int MapSum(Dictionary<int, int> values)
            {
                var checksum = 0;
                foreach (var pair in values)
                {
                    checksum = checksum * 31 + pair.Key * 3 + pair.Value;
                }
                return checksum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Words(Dictionary<string, string> values)
            {
                var checksum = 0;
                foreach (var pair in values)
                {
                    checksum = checksum * 31 + pair.Key.Length * 7 + (pair.Value?.Length ?? -1);
                }
                return checksum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int KeysAndValues(Dictionary<int, int> values)
            {
                var checksum = 0;
                foreach (var key in values.Keys)
                {
                    checksum = checksum * 31 + key;
                }
                foreach (var value in values.Values)
                {
                    checksum = checksum * 17 + value;
                }
                return checksum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static long Points(Dictionary<int, Point> values)
            {
                long checksum = 0;
                foreach (var pair in values)
                {
                    checksum = checksum * 31 + pair.Key + pair.Value.X * 7 + pair.Value.Y * 3;
                }
                return checksum;
            }

            // The non-generic enumerator a foreach over IDictionary takes, through its interface.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Entries(Dictionary<int, int> values)
            {
                var checksum = 0;
                foreach (DictionaryEntry entry in (IDictionary)values)
                {
                    checksum = checksum * 31 + (int)entry.Key * 3 + (int)entry.Value;
                }
                return checksum;
            }

            // A change during the walk ends it with InvalidOperationException at the next MoveNext; a removal does not.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Change(Dictionary<int, int> values, HashSet<int> set, int change)
            {
                var seen = 0;
                try
                {
                    if (change < 4)
                    {
                        foreach (var pair in values)
                        {
                            seen++;
                            if (pair.Key == 3)
                            {
                                switch (change)
                                {
                                    case 0: values[100] = 1; break;
                                    case 1: values[3] = 9; break;
                                    case 2: values.Clear(); break;
                                    default: values.Remove(pair.Key); break;
                                }
                            }
                        }
                    }
                    else
                    {
                        foreach (var value in set)
                        {
                            seen++;
                            if (value == 3)
                            {
                                if (change == 4) set.Add(100);
                                else set.Remove(value);
                            }
                        }
                    }
                    return -seen;
                }
                catch (InvalidOperationException)
                {
                    return 1000 + seen;
                }
            }

            // A walk that ends leaves the enumerator past its end, where MoveNext keeps returning false and Current is default.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Exhaust(Dictionary<int, int> values)
            {
                var enumerator = values.GetEnumerator();
                var steps = 0;
                while (enumerator.MoveNext())
                {
                    steps++;
                }
                // In a loop, but its result is a forward branch's condition, not the loop's.
                var misses = 0;
                for (var extra = 0; extra < 3; extra++)
                {
                    if (!enumerator.MoveNext())
                    {
                        misses++;
                    }
                }
                if (misses != 3)
                {
                    return -1;
                }
                return steps * 100 + enumerator.Current.Key + enumerator.Current.Value;
            }

            // A struct's method with a loop of its own that a loop calls, but whose result is not the loop's condition.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Counts(int[] slots, int rounds)
            {
                var counter = new Counter(slots);
                var total = 0;
                for (var round = 0; round < rounds; round++)
                {
                    total = total * 3 + counter.CountNonZero();
                }
                return total;
            }
        }

        public struct Point
        {
            public int X;
            public long Y;
        }

        public struct Counter
        {
            private readonly int[] _slots;

            public Counter(int[] slots) => _slots = slots;

            // Past the 100 IL bytes of the by-reference tier, and it loops: only a loop condition's rule could take it.
            public int CountNonZero()
            {
                var count = 0;
                var weight = 0;
                for (var index = 0; index < _slots.Length; index++)
                {
                    var slot = _slots[index];
                    if (slot != 0)
                    {
                        count++;
                        weight += slot * 3 + (slot >> 2) - (slot & 5);
                    }
                    else
                    {
                        weight ^= index * 7 + 1;
                    }
                }
                return count * 1000 + (weight & 511) + _slots.Length % 7 - (_slots.Length >> 3) + (count ^ weight) % 13;
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var map = new Dictionary<int, int>();
                var set = new HashSet<int>();
                for (var index = 0; index < 30 + input % 10; index++)
                {
                    map[index] = index * index;
                    set.Add(index * 7);
                }
                if (input >= 10 && input < 20)
                {
                    return Walks.Change(map, set, input - 10);
                }
                // Free entries the walks step past.
                for (var index = 0; index < 30; index += 4)
                {
                    map.Remove(index);
                    set.Remove(index * 7);
                }
                switch (input)
                {
                    case 0:
                    case 1:
                        return Walks.SetSum(set) ^ Walks.MapSum(map) ^ Walks.SetSum(new HashSet<int>()) ^ Walks.MapSum(new Dictionary<int, int>());
                    case 2:
                        var words = new Dictionary<string, string>();
                        for (var index = 0; index < 12; index++)
                        {
                            words[new string('k', index + 1)] = index % 3 == 0 ? null! : new string('v', index);
                        }
                        words.Remove("kk");
                        return Walks.Words(words);
                    case 3:
                        return Walks.KeysAndValues(map);
                    case 4:
                        var points = new Dictionary<int, Point>();
                        for (var index = 0; index < 20; index++)
                        {
                            points[index] = new Point { X = index * 5, Y = index * 1000L };
                        }
                        points.Remove(7);
                        var sum = Walks.Points(points);
                        return (int)sum ^ (int)(sum >> 32);
                    case 5:
                        return Walks.Entries(map);
                    case 6:
                        return Walks.Exhaust(map);
                    default:
                        var slots = new int[40];
                        for (var index = 0; index < slots.Length; index += 3)
                        {
                            slots[index] = index + 1;
                        }
                        return Walks.Counts(slots, input);
                }
            }
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void OptimizedBuildsInlineTheHashCollectionEnumeratorsMoveNextAndKeepTheirChecks(
        WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("HashCollectionForeachInlining", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        if (preset is FinalWasmOptimization.Oz or FinalWasmOptimization.O3)
        {
            var constructors = result.Program.ConstructedMethods.Values.Select(static method => method.Method.Definition)
                .Where(static method => method.Name == ".ctor").Select(static method => $"::0x{method.Key.MetadataToken:x8}").ToHashSet();
            foreach (var walk in new[]
            {
                "Walks::SetSum", "Walks::MapSum", "Walks::Words", "Walks::KeysAndValues", "Walks::Points", "Walks::Change",
            })
            {
                // Oz may keep a dictionary enumerator's constructor, which runs once a walk, a call for its size.
                var calls = Regex.Matches(Function(assets, result, walk), EnumeratorCall).Select(static call => call.Value)
                    .Where(call => preset != FinalWasmOptimization.Oz || !constructors.Any(token => call.Contains(token, StringComparison.Ordinal)));
                Assert.Empty(calls.Select(call => $"{walk}: {call}"));
            }
            // At Oz a MoveNext whose result is not a loop's condition stays a call: the extra calls past a walk's end, whose
            // result is a forward branch's condition in a loop.
            if (preset == FinalWasmOptimization.Oz) Assert.Matches(EnumeratorCall, Function(assets, result, "Walks::Exhaust"));
            // A loop that only calls a struct's looping method keeps the call.
            Assert.Matches(@"call \$Counter::CountNonZero", Function(assets, result, "Walks::Counts"));
        }

        // As desktop .NET computes them: sets and dictionaries with freed entries, and empty ones; string keys and null
        // values; key and value collections; struct values; the non-generic enumerator; a walk run past its end; a loop
        // calling a struct's looping method; and changes during a walk: an added key, an overwritten value, Clear and a
        // removal of the current key, and a set's Add and Remove.
        foreach (var (input, expected) in new[]
        {
            (0, -222433959), (1, -1452265177), (2, -230588121), (3, -1258512000), (4, 2035449108), (5, 2016720118),
            (6, 2800), (7, 15756688), (10, 1004), (11, -31), (12, -4), (13, -33), (14, -34), (15, -35),
        })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    private static string Function(TestAssets assets, CompilationResult result, string name)
    {
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        var function = Regex.Match(printed.StandardOutput,
            $@"\(func \${Regex.Escape(name)}\b.*?(?=\n  \(func |\n  \(type |\z)", RegexOptions.Singleline);
        Assert.True(function.Success, $"{name} was not emitted.");
        return function.Value;
    }
}
