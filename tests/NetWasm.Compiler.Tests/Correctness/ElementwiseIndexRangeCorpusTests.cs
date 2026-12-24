// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A loop whose index leaves its array or span part way, by running past the end or by wrapping round int, throws at
// the element desktop throws at, with the elements before it read or stored and no others: the arrays beside it keep
// their values. A span's elements are checked against that span's length, whatever other span the loop reads, however
// the span was sliced, and when the loop gives it another value.
public sealed class ElementwiseIndexRangeCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ElementwiseIndexRange;

        public static class EntryPoint
        {
            private static int s_sum;

            public static int Run(int input)
            {
                var hash = 17;
                for (var size = 0; size <= 9; size++)
                {
                    int[] before = Ints(8, 3), data = Ints(size, 7), after = Ints(8, 11);
                    s_sum = 0;
                    var thrown = 0;
                    try
                    {
                        switch (input)
                        {
                            case 0: ReadWrapped(data, int.MinValue, int.MaxValue); break;
                            case 1: StoreWrapped(data, int.MinValue, int.MaxValue); break;
                            case 2: ReadFar(data, -65535, int.MaxValue); break;
                            case 3: StoreFar(data, -65535, int.MaxValue); break;
                            case 4: ReadFar(data, int.MaxValue - 65540, int.MaxValue); break;
                            case 5: StoreFar(data, int.MaxValue - 65540, int.MaxValue); break;
                            case 6: StoreFrom(data, -1, size); break;
                            case 7: StoreFrom(data, 0, size + 1); break;
                            case 8: TwoSpans(before, data, 8); break;
                            case 9: TwoSpans(data, before, 8); break;
                            case 10: Sliced(before, size / 2, size / 3, 8); break;
                            case 11: SlicedInLoop(before, size); break;
                            case 12: Exchanged(before, data, 8); break;
                            case 13: SpanFrom(data, -1, size); break;
                            default: SpanFrom(data, -3, int.MaxValue); break;
                        }
                    }
                    catch (IndexOutOfRangeException) { thrown = 1; }
                    catch (ArgumentOutOfRangeException) { thrown = 2; }
                    hash = Mix(Mix(hash, thrown), s_sum);
                    foreach (var value in before) hash = Mix(hash, value);
                    foreach (var value in data) hash = Mix(hash, value);
                    foreach (var value in after) hash = Mix(hash, value);
                }
                return hash;
            }

            // The first index is 2 and the second 3.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void ReadWrapped(int[] data, int start, int end)
            {
                var sum = 0;
                for (var i = start; i < end; i++)
                {
                    sum += data[i - 2147483646] + 1;
                    s_sum = sum;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void StoreWrapped(int[] data, int start, int end)
            {
                for (var i = start; i < end; i++) data[i - 2147483646] = i;
            }

            // The largest constant the vector form indexes with.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void ReadFar(int[] data, int start, int end)
            {
                var sum = 0;
                try
                {
                    for (var i = start; i < end; i++) sum += data[i + 65535] + 1;
                }
                finally
                {
                    s_sum = sum;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void StoreFar(int[] data, int start, int end)
            {
                for (var i = start; i < end; i++) data[i + 65535] = i * 3;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void StoreFrom(int[] data, int start, int end)
            {
                for (var i = start; i < end; i++) data[i] = i * 3;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void TwoSpans(ReadOnlySpan<int> first, ReadOnlySpan<int> second, int end)
            {
                var sum = 0;
                for (var i = 0; i < end; i++) sum += first[i] ^ second[i];
                s_sum = sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Sliced(ReadOnlySpan<int> data, int start, int length, int end)
            {
                s_sum = Sum(data.Slice(start, length), length);
                s_sum = Sum(data.Slice(start, length), end);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Sum(ReadOnlySpan<int> data, int end)
            {
                var sum = 0;
                for (var i = 0; i < end; i++) sum += data[i] + 1;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SlicedInLoop(ReadOnlySpan<int> data, int end)
            {
                var sum = 0;
                for (var i = 0; i < end; i++)
                {
                    sum += data[i] + 1;
                    data = data.Slice(1);
                }
                s_sum = sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Exchanged(ReadOnlySpan<int> data, ReadOnlySpan<int> other, int end)
            {
                var sum = 0;
                for (var i = 0; i < end; i++)
                {
                    sum += data[i] + 1;
                    data = other;
                }
                s_sum = sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SpanFrom(ReadOnlySpan<int> data, int start, int end)
            {
                var sum = 0;
                for (var i = start; i < end; i++) sum += data[i + 1] + 1;
                s_sum = sum;
            }

            private static int[] Ints(int size, int seed)
            {
                var data = new int[size];
                for (var index = 0; index < size; index++) data[index] = index * seed - 5;
                return data;
            }

            private static int Mix(int hash, int value) => unchecked(hash * 31 + value);

            public static int Trace() => 0;
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AnIndexOutOfRangeThrowsWhereDesktopsDoes(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "ElementwiseIndexRangeCorpus" + optimization,
            "NetWasm.Correctness.ElementwiseIndexRange",
            Source,
            [.. Enumerable.Range(0, 15)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });
}
