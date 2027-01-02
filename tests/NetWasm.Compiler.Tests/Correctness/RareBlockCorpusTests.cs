// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops that add to a buffer in a local, which grows in a call few of its additions make. Its fields are in locals while the
// loop runs, and the call changes all of them.
public sealed class RareBlockCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void LoopsWithARareCallMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("RareBlocks", "NetWasm.Correctness.RareBlocks", Source, [.. Enumerable.Range(0, 18)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.RareBlocks;

        public struct Numbers
        {
            private int[] _items;
            private int _count;
            private int _limit;
            public static int Grown;

            public Numbers(int size, int limit = int.MaxValue) { _items = new int[size]; _count = 0; _limit = limit; }

            public readonly int Count => _count;

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void Add(int value)
            {
                var items = _items;
                var count = _count;
                if ((uint)count < (uint)items.Length)
                {
                    items[count] = value;
                    _count = count + 1;
                }
                else
                {
                    Grow(value);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private void Grow(int value)
            {
                Grown++;
                if (_count >= _limit) throw new InvalidOperationException("full at " + _count);
                var items = new int[_items.Length * 2 + 1];
                Array.Copy(_items, items, _count);
                _items = items;
                _items[_count++] = value;
            }

            public readonly int Hash()
            {
                var hash = 17 + _items.Length;
                for (var index = 0; index < _count; index++) hash = hash * 31 + _items[index];
                return hash * 31 + _count;
            }
        }

        public ref struct Names
        {
            private Span<string> _items;
            private int _count;

            public Names(int size) { _items = new string[size]; _count = 0; }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public void Add(string value)
            {
                var items = _items;
                var count = _count;
                if ((uint)count < (uint)items.Length)
                {
                    items[count] = value;
                    _count = count + 1;
                }
                else
                {
                    Grow(value);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private void Grow(string value)
            {
                Numbers.Grown++;
                var items = new string[_items.Length * 2 + 1];
                _items.CopyTo(items);
                _items = items;
                _items[_count++] = value;
            }

            public readonly int Hash()
            {
                var hash = 17 + _items.Length;
                foreach (var name in _items[.._count]) hash = hash * 31 + name.Length * 7 + name[0];
                return hash;
            }
        }

        public static class EntryPoint
        {
            private static readonly int[] Sizes = [0, 1, 2, 3, 4, 5, 7, 8, 17, 100];

            public static int Trace() => Numbers.Grown;

            public static int Run(int input)
            {
                var hash = 0;
                foreach (var size in Sizes) hash = hash * 31 + One(input, size) + Numbers.Grown;
                return hash;
            }

            private static int One(int input, int size) => input switch
            {
                0 => Counted(size),
                1 => Filtered(Values(size)),
                2 => SteppedInTheTest(size),
                3 => TwoBuffers(size),
                4 => LeftEarly(Values(size)),
                5 => Nested(size),
                6 => FullInATry(size),
                7 => FullInTheCaller(size),
                8 => TwoCounters(size),
                9 => References(Values(size)),
                10 => UntilItHolds(size),
                11 => AddedTwice(Values(size)),
                12 => OneAfterTheOther(Values(size)),
                13 => FilteredReferences(size),
                14 => WhileInATry(size),
                15 => Caught(size),
                16 => ForEachInATry(Values(size)),
                17 => ForEachInATryWithBoth(Values(size)),
                _ => 0,
            };

            private static int[] Values(int size)
            {
                var values = new int[size];
                for (var index = 0; index < size; index++) values[index] = index * 7 % 11 - 3;
                return values;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Counted(int size)
            {
                var numbers = new Numbers(2);
                for (var index = 0; index < size; index++) numbers.Add(index * 3);
                return numbers.Hash();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Filtered(int[] values)
            {
                var numbers = new Numbers(0);
                foreach (var value in values)
                {
                    if ((value & 1) == 0) numbers.Add(value);
                }
                return numbers.Hash();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SteppedInTheTest(int size)
            {
                var numbers = new Numbers(1);
                var index = 0;
                while (index++ < size) numbers.Add(index);
                return numbers.Hash() * 31 + index;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TwoBuffers(int size)
            {
                var even = new Numbers(1);
                var odd = new Numbers(3);
                for (var index = 0; index < size; index++)
                {
                    if ((index & 1) == 0) even.Add(index);
                    else odd.Add(-index);
                }
                return even.Hash() * 31 + odd.Hash();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LeftEarly(int[] values)
            {
                var numbers = new Numbers(1);
                var index = 0;
                for (; index < values.Length; index++)
                {
                    if (values[index] == 6 && index > 9) break;
                    numbers.Add(values[index]);
                }
                return numbers.Hash() * 31 + index;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Nested(int size)
            {
                var numbers = new Numbers(1);
                for (var row = 0; row < 4; row++)
                {
                    for (var column = 0; column < size; column++) numbers.Add(row * 100 + column);
                    numbers.Add(-row);
                }
                return numbers.Hash();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FullInATry(int size)
            {
                var numbers = new Numbers(1, 7);
                var index = 0;
                try
                {
                    for (; index < size; index++) numbers.Add(index);
                }
                catch (InvalidOperationException error)
                {
                    return numbers.Hash() * 31 + index + error.Message.Length;
                }
                return numbers.Hash() * 31 + index;
            }

            // A try that begins with the loop. The handler and the code after it add to a buffer again.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WhileInATry(int size)
            {
                var names = new Names(1);
                var left = size;
                try { while (left-- > 0) names.Add(Name(left, 9)); }
                catch (InvalidOperationException) { for (var index = 0; index < 5; index++) names.Add("c" + index); }
                for (var index = 0; index < 5; index++) names.Add("a" + index);
                return names.Hash();
            }

            private static int Caught(int size)
            {
                try { return ForInATry(size); }
                catch (InvalidOperationException) { return -1; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ForInATry(int size)
            {
                var names = new Names(1);
                try { for (var index = 0; index < size; index++) names.Add(Name(index, 90)); }
                finally { for (var index = 0; index < 5; index++) names.Add("f" + index); }
                for (var index = 0; index < 5; index++) names.Add("a" + index);
                return names.Hash();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ForEachInATry(int[] values)
            {
                var names = new Names(1);
                try { foreach (var value in values) names.Add(Name(value, 7)); }
                catch (InvalidOperationException) { for (var index = 0; index < 5; index++) names.Add("c" + index); }
                for (var index = 0; index < 5; index++) names.Add("a" + index);
                return names.Hash();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ForEachInATryWithBoth(int[] values)
            {
                var names = new Names(1);
                try { foreach (var value in values) names.Add(Name(value, 6)); }
                catch (InvalidOperationException) { for (var index = 0; index < 5; index++) names.Add("c" + index); }
                finally { for (var index = 0; index < 5; index++) names.Add("f" + index); }
                for (var index = 0; index < 5; index++) names.Add("a" + index);
                return names.Hash();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Name(int value, int most) => value < most ? "n" + value : throw new InvalidOperationException();

            private static int FullInTheCaller(int size)
            {
                try
                {
                    return Fill(size);
                }
                catch (InvalidOperationException error)
                {
                    return error.Message.Length;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Fill(int size)
            {
                var numbers = new Numbers(1, 15);
                for (var index = 0; index < size; index++) numbers.Add(index);
                return numbers.Hash();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TwoCounters(int size)
            {
                var numbers = new Numbers(1);
                var down = size * 2;
                for (var index = 0; index < size; index++, down -= 2) numbers.Add(down);
                return numbers.Hash() * 31 + down;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int References(int[] values)
            {
                var names = new Names(1);
                foreach (var value in values) names.Add(value.ToString());
                return names.Hash();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UntilItHolds(int size)
            {
                var numbers = new Numbers(1);
                for (var index = 0; numbers.Count < size; index++) numbers.Add(index * index);
                return numbers.Hash();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AddedTwice(int[] values)
            {
                var numbers = new Numbers(1);
                foreach (var value in values)
                {
                    numbers.Add(value);
                    if (value > 2) numbers.Add(-value);
                }
                return numbers.Hash();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OneAfterTheOther(int[] values)
            {
                var numbers = new Numbers(1);
                foreach (var value in values) numbers.Add(value);
                for (var index = values.Length - 1; index >= 0; index--) numbers.Add(values[index] * 2);
                return numbers.Hash();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FilteredReferences(int size)
            {
                var words = new string[size];
                for (var index = 0; index < size; index++) words[index] = index.ToString();
                var names = new Names(1);
                foreach (var word in words)
                {
                    if (word.Length > 1 || word[0] > '2') names.Add(word);
                }
                return names.Hash();
            }
        }
        """;
}
