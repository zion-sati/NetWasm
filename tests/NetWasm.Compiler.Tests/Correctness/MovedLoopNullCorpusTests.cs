// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A loop that adds to a buffer has its null check ahead of it, once for all the elements up to the next growth. Where the span
// is over nothing, or becomes that by growing, it throws at the element where it threw before, with what was done until then.
public sealed class MovedLoopNullCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    public void LoopsOverNothingMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("MovedLoopNulls", "NetWasm.Correctness.MovedLoopNulls", Source, [.. Enumerable.Range(0, 7)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ExecuteWasm64 = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.MovedLoopNulls;

        public ref struct Numbers
        {
            private Span<int> _items;
            private int _count;
            private readonly int _lost;

            // At its growth number lost the buffer starts over with its items nowhere, so the next one is at address zero: an access
            // through a reference throws only there.
            public Numbers(Span<int> items, int lost = int.MaxValue) { _items = items; _count = 0; _lost = lost; }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void Add(int value)
            {
                var items = _items;
                var count = _count;
                if ((uint)count < (uint)items.Length)
                {
                    items[count] = value;
                    _count = count + 1;
                    EntryPoint.Added++;
                }
                else
                {
                    Grow(value);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private void Grow(int value)
            {
                EntryPoint.Grown++;
                var items = new int[_items.Length * 2 + 1];
                _items.CopyTo(items);
                items[_count++] = value;
                _items = items;
                if (EntryPoint.Grown < _lost) return;
                _items = EntryPoint.Nowhere(items.Length);
                _count = 0;
            }

            public readonly int Hash()
            {
                var hash = 17 + _items.Length;
                foreach (var item in _items[.._count]) hash = hash * 31 + item;
                return hash;
            }
        }

        public static class EntryPoint
        {
            public static int Added;
            public static int Grown;

            public static int Trace() => Added * 100 + Grown;

            public static Span<int> Nowhere(int length) => MemoryMarshal.CreateSpan(ref Unsafe.NullRef<int>(), length);

            public static int Run(int input)
            {
                Added = 0;
                Grown = 0;
                try
                {
                    return input switch
                    {
                        0 => Counted(new Numbers(default), 20),
                        1 => Counted(new Numbers(new int[3]), 20),
                        2 => Counted(new Numbers(Nowhere(4)), 20),
                        3 => Counted(new Numbers(new int[1], lost: 3), 40),
                        4 => Filtered(new Numbers(new int[2]), null),
                        5 => Read(new Numbers(new int[2]), Nowhere(5)),
                        6 => FromBehind(new Numbers(new int[2]), [1, 2, 3]),
                        _ => 0,
                    };
                }
                catch (NullReferenceException) { return -1000 - Trace(); }
                catch (IndexOutOfRangeException) { return -2000 - Trace(); }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Counted(Numbers numbers, int size)
            {
                for (var index = 0; index < size; index++) numbers.Add(index * 3);
                return numbers.Hash();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Filtered(Numbers numbers, int[] values)
            {
                foreach (var value in values)
                {
                    if ((value & 1) == 0) numbers.Add(value);
                }
                return numbers.Hash();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Read(Numbers numbers, ReadOnlySpan<int> values)
            {
                foreach (var value in values) numbers.Add(value);
                return numbers.Hash();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FromBehind(Numbers numbers, int[] values)
            {
                for (var index = 0; index < 5; index++) numbers.Add(values[index + values.Length]);
                return numbers.Hash();
            }
        }
        """;
}
