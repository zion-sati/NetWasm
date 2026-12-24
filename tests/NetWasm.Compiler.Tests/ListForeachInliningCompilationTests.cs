// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A foreach over a List<T> calls its struct enumerator's MoveNext on the address of a local in every iteration. At Oz
// and O3 MoveNext, with its version check, inlines into the loop, as .NET's JIT inlines it, and the enumerator's fields stay in
// locals; a change to the list during the walk still ends it with InvalidOperationException. A user's struct enumerator
// of the same shape inlines as well, as does one whose MoveNext loops (HashCollectionForeachInliningCompilationTests),
// and it still walks as on desktop.
public sealed class ListForeachInliningCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        public static class Walks
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Sum(List<int> values)
            {
                var checksum = 0;
                foreach (var value in values)
                {
                    checksum = checksum * 31 + value;
                }
                return checksum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Lengths(List<string> values)
            {
                var checksum = 0;
                foreach (var value in values)
                {
                    checksum = checksum * 31 + value.Length;
                }
                return checksum;
            }

            // Each change to the list during the walk must end it with InvalidOperationException, at the next MoveNext.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Change(List<int> values, int change)
            {
                var seen = 0;
                try
                {
                    foreach (var value in values)
                    {
                        seen++;
                        if (value == 3)
                        {
                            switch (change)
                            {
                                case 0: values.Add(value); break;
                                case 1: values.RemoveAt(values.Count - 1); break;
                                case 2: values[0] = 7; break;
                                case 3: values.Clear(); break;
                                case 4: values.Insert(0, 1); break;
                                default: values.Sort(); break;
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

            // A walk that ends leaves the enumerator past its end, where MoveNext keeps returning false.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Exhaust(List<int> values)
            {
                var enumerator = values.GetEnumerator();
                var steps = 0;
                while (enumerator.MoveNext())
                {
                    steps++;
                }
                for (var extra = 0; extra < 3; extra++)
                {
                    if (enumerator.MoveNext())
                    {
                        return -1;
                    }
                }
                return steps * 100 + enumerator.Current;
            }
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static long Points(List<Point> values)
            {
                long checksum = 0;
                foreach (var value in values)
                {
                    checksum = checksum * 31 + value.X * 7 + value.Y * 3 + value.Z;
                }
                return checksum;
            }

            // Each walk keeps its own enumerator, so the inner one ends on every outer step.
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Pairs(List<int> values)
            {
                var checksum = 0;
                foreach (var outer in values)
                {
                    foreach (var inner in values)
                    {
                        checksum = checksum * 17 + (outer ^ inner);
                    }
                }
                return checksum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Ring(Ring ring, bool change)
            {
                var seen = 0;
                try
                {
                    foreach (var value in ring)
                    {
                        seen = seen * 31 + value;
                        if (change && value == 3)
                        {
                            ring.Push(9);
                        }
                    }
                    return seen;
                }
                catch (InvalidOperationException)
                {
                    return 1000 + seen % 1000;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Sparse(Sparse sparse)
            {
                var checksum = 0;
                foreach (var value in sparse)
                {
                    checksum = checksum * 31 + value;
                }
                return checksum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Map(Dictionary<int, int> values, bool change)
            {
                var checksum = 0;
                try
                {
                    foreach (var pair in values)
                    {
                        checksum = checksum * 31 + pair.Key * 3 + pair.Value;
                        if (change && pair.Key == 3)
                        {
                            values[100] = 1;
                        }
                    }
                    return checksum;
                }
                catch (InvalidOperationException)
                {
                    return 1000;
                }
            }
        }

        public struct Point
        {
            public int X;
            public long Y;
            public short Z;
        }

        // A user's collection with a struct enumerator of List<T>'s shape: a version check that calls a throw helper.
        public sealed class Ring
        {
            private readonly int[] _items = new int[64];
            private int _count;
            private int _version;

            public void Push(int value)
            {
                _items[_count++ & 63] = value;
                _version++;
            }

            public Enumerator GetEnumerator() => new(this);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Changed() => throw new InvalidOperationException("changed");

            public struct Enumerator
            {
                private readonly Ring _ring;
                private readonly int _version;
                private int _index;
                private int _current;

                internal Enumerator(Ring ring)
                {
                    _ring = ring;
                    _version = ring._version;
                    _index = 0;
                    _current = 0;
                }

                public bool MoveNext()
                {
                    if (_version != _ring._version)
                    {
                        Changed();
                    }
                    if (_index < _ring._count)
                    {
                        _current = _ring._items[_index++];
                        return true;
                    }
                    return false;
                }

                public int Current => _current;
            }
        }

        // A struct enumerator whose MoveNext loops over empty slots, as Dictionary's does.
        public sealed class Sparse
        {
            private readonly int[] _slots;

            public Sparse(int[] slots) => _slots = slots;

            public Enumerator GetEnumerator() => new(_slots);

            public struct Enumerator
            {
                private readonly int[] _slots;
                private int _index;
                private int _current;

                internal Enumerator(int[] slots)
                {
                    _slots = slots;
                    _index = 0;
                    _current = 0;
                }

                public bool MoveNext()
                {
                    while (_index < _slots.Length)
                    {
                        var value = _slots[_index++];
                        if (value != 0)
                        {
                            _current = value;
                            return true;
                        }
                    }
                    return false;
                }

                public int Current => _current;
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var values = new List<int>();
                for (var index = 0; index < 40 + input; index++)
                {
                    values.Add(index * 7 % 11);
                }
                if (input < 10)
                {
                    var words = new List<string>();
                    for (var index = 0; index < 20 + input; index++)
                    {
                        words.Add(new string('x', index % 5));
                    }
                    return Walks.Sum(values) ^ Walks.Lengths(words) ^ Walks.Sum(new List<int>()) ^ Walks.Exhaust(values);
                }
                if (input < 20)
                {
                    return Walks.Change(values, input - 10);
                }
                switch (input)
                {
                    case 20:
                        var points = new List<Point>();
                        for (var index = 0; index < 30; index++)
                        {
                            points.Add(new Point { X = index, Y = index * 1000L, Z = (short)-index });
                        }
                        return (int)Walks.Points(points) ^ (int)(Walks.Points(points) >> 32);
                    case 21:
                        return Walks.Pairs(values);
                    case 22:
                    case 23:
                        var ring = new Ring();
                        for (var index = 0; index < 10; index++)
                        {
                            ring.Push(index);
                        }
                        return Walks.Ring(ring, input == 23);
                    case 24:
                        var slots = new int[50];
                        for (var index = 0; index < slots.Length; index += 3)
                        {
                            slots[index] = index + 1;
                        }
                        return Walks.Sparse(new Sparse(slots));
                    default:
                        var map = new Dictionary<int, int>();
                        for (var index = 0; index < 20; index++)
                        {
                            map[index] = index * index;
                        }
                        return Walks.Map(map, input == 26);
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
    public void OptimizedBuildsInlineTheListEnumeratorsMoveNextAndKeepItsVersionCheck(
        WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ListForeachInlining", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        if (preset is FinalWasmOptimization.Oz or FinalWasmOptimization.O3)
        {
            foreach (var walk in new[]
            {
                "Walks::Sum", "Walks::Lengths", "Walks::Change", "Walks::Exhaust", "Walks::Points", "Walks::Pairs",
            })
            {
                Assert.DoesNotMatch(@"call \$[^\n]*List`1\+Enumerator", Function(assets, result, walk));
            }
            // A user's enumerator of the same shape inlines too.
            Assert.DoesNotMatch(@"call \$[^\n]*Ring\+Enumerator", Function(assets, result, "Walks::Ring"));
        }

        // As desktop .NET computes them: the walks' checksums; each change made during a walk (Add, RemoveAt, the
        // indexer, Clear, Insert, Sort) ending it at the next MoveNext, after the third element; a list of structs;
        // nested walks of one list; a user's enumerator, unchanged and changed; one that skips empty slots; and a
        // dictionary, unchanged and changed.
        foreach (var (input, expected) in new[]
        {
            (0, -801981048), (1, 854309337), (5, -235579242),
            (10, 1003), (11, 1003), (12, 1003), (13, 1003), (14, 1003), (15, 1003),
            (20, 17302300), (21, -1475392732), (22, 165029893), (23, 1026), (24, 1022865945),
            (25, -2112168932), (26, 1000),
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
