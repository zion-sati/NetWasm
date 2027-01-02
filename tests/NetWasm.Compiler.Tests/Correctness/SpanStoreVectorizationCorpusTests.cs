// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops that store lane-wise expressions through spans, into arrays from spans and into spans from arrays, against
// desktop .NET. Every length from none to past five vectors runs, so every remainder does. Memory two accesses share is
// tried at every distance either side of a vector, whole elements apart and single bytes apart: a store that an earlier
// or later iteration reads must be seen exactly when desktop's loop sees it. So must a value read before a store of the
// same iteration writes its element, whether a fold, another store or a copy reads it later, through arrays as through
// spans. Loops that leave a span part way keep what they stored until then.
public sealed class SpanStoreVectorizationCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace NetWasm.Correctness.SpanStores;

        public static class EntryPoint
        {
            public static int Run(int input)
            {
                var hash = 17;
                for (var size = 0; size <= 21; size++)
                {
                    hash = Mix(hash, input switch
                    {
                        0 => Sum(SpanToArray(Ints(size, 3))),
                        1 => SpanToSpan(size),
                        2 => InPlace(Ints(size, 7)),
                        3 => Compound(Ints(size, 5), size),
                        4 => Overlaps(size),
                        5 => ArrayUnderSpan(size),
                        6 => ByteOverlaps(size),
                        7 => TwoStores(size),
                        8 => FoldBeforeStore(size),
                        9 => CopyBeforeStore(size),
                        10 => CopyBeforeSpanStore(size),
                        11 => PastTheEnd(size),
                        12 => PastTheSource(size),
                        13 => Unsigned(size),
                        14 => Longs(size),
                        15 => Floats(size),
                        16 => Doubles(size),
                        17 => Stencils(size),
                        18 => LastCopy(size),
                        19 => Fills(size),
                        20 => Stack(size),
                        21 => Empty(size),
                        22 => FoldAtAnotherOffset(size),
                        23 => UnsafeStores(size),
                        24 => ReadsWritten(size),
                        25 => FixedLengths(size),
                        26 => PastAFixedLength(size),
                        _ => BeforeTheStart(size),
                    });
                }
                return hash;
            }

            // SelectToArray's loop over a list's elements.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int[] SpanToArray(ReadOnlySpan<int> source)
            {
                var result = new int[source.Length];
                for (var i = 0; i < result.Length; i++) result[i] = source[i] * 2 + 1;
                return result;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Map(ReadOnlySpan<int> source, Span<int> target, int factor)
            {
                for (var i = 0; i < source.Length; i++) target[i] = source[i] * factor - i;
            }

            private static int SpanToSpan(int size)
            {
                var target = new int[size + 5];
                Map(Ints(size, 3), target.AsSpan(2), 5);
                return Sum(target);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InPlace(Span<int> values)
            {
                for (var i = 0; i < values.Length; i++) values[i] = values[i] * 2 + i;
                return Sum(values);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Compound(Span<int> values, int addend)
            {
                for (var i = 0; i < values.Length; i++) values[i] += addend;
                for (var i = 0; i < values.Length; i++) values[i] ^= i << 2;
                return Sum(values);
            }

            // Source and target over one array, from ten elements before to ten after.
            private static int Overlaps(int size)
            {
                var hash = 1;
                for (var distance = -10; distance <= 10; distance++)
                {
                    var data = Ints(size + 24, 3);
                    Map(data.AsSpan(11, size), data.AsSpan(11 + distance, size), 3);
                    hash = Mix(hash, Sum(data));
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void MapFromArray(int[] source, Span<int> target)
            {
                for (var i = 0; i < target.Length; i++) target[i] = source[i + 1] + 9;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void MapToArray(ReadOnlySpan<int> source, int[] target)
            {
                for (var i = 0; i < source.Length; i++) target[i] = source[i] ^ 0x5A5A;
            }

            private static int ArrayUnderSpan(int size)
            {
                var hash = 1;
                for (var start = 0; start <= 9; start++)
                {
                    var data = Ints(size + 12, 7);
                    MapFromArray(data, data.AsSpan(start, size));
                    hash = Mix(hash, Sum(data));
                    MapToArray(data.AsSpan(start, size), data);
                    hash = Mix(hash, Sum(data));
                }
                return hash;
            }

            // The target from twenty bytes before the source to twenty after, so elements overlap in part.
            private static int ByteOverlaps(int size)
            {
                var hash = 1;
                for (var distance = -20; distance <= 20; distance++)
                {
                    var data = new byte[size * 4 + 44];
                    for (var i = 0; i < data.Length; i++) data[i] = (byte)(i * 37 + 11);
                    var source = MemoryMarshal.Cast<byte, int>(data.AsSpan(20, size * 4));
                    var target = MemoryMarshal.Cast<byte, int>(data.AsSpan(20 + distance, size * 4));
                    Map(source, target, 7);
                    foreach (var value in data) hash = Mix(hash, value);
                }
                return hash;
            }

            // The second target may be the source, or the first target some elements on.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Both(ReadOnlySpan<int> source, Span<int> first, Span<int> second)
            {
                for (var i = 0; i < source.Length; i++)
                {
                    first[i] = source[i] + 1;
                    second[i] = source[i] * 3;
                }
            }

            private static int TwoStores(int size)
            {
                var hash = 1;
                for (var distance = -6; distance <= 6; distance++)
                {
                    var data = Ints(size * 2 + 20, 11);
                    var source = data.AsSpan(8, size);
                    Both(source, data.AsSpan(8 + distance, size), new int[size]);
                    hash = Mix(hash, Sum(data));
                    Both(source, new int[size], data.AsSpan(8 + distance, size));
                    hash = Mix(hash, Sum(data));
                    Both(Ints(size, 2), source, data.AsSpan(8 + distance, size));
                    hash = Mix(hash, Sum(data));
                }
                return hash;
            }

            // The fold reads an element before the store of the same iteration writes it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FoldThenStore(int[] source, int[] target)
            {
                var sum = 0;
                for (var i = 0; i < source.Length; i++)
                {
                    sum += source[i] + 1;
                    target[i] = source[i] * 2;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FoldThenSpanStore(ReadOnlySpan<int> source, Span<int> target)
            {
                var sum = 0;
                for (var i = 0; i < source.Length; i++)
                {
                    sum += source[i] ^ 3;
                    target[i] = source[i] * 2;
                }
                return sum;
            }

            private static int FoldBeforeStore(int size)
            {
                int[] same = Ints(size, 3), other = new int[size];
                var hash = Mix(FoldThenStore(same, other), Sum(other));
                hash = Mix(Mix(hash, FoldThenStore(same, same)), Sum(same));
                hash = Mix(Mix(hash, FoldThenSpanStore(same, other)), Sum(other));
                return Mix(Mix(hash, FoldThenSpanStore(same, same)), Sum(same));
            }

            // Both stores use the element as it was before the first.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void CopyTwice(int[] source, int[] first, int[] second)
            {
                for (var i = 0; i < source.Length; i++)
                {
                    var value = source[i];
                    first[i] = value + 1;
                    second[i] = value + 2;
                }
            }

            private static int CopyBeforeStore(int size)
            {
                int[] same = Ints(size, 3), other = new int[size], third = new int[size];
                CopyTwice(same, other, third);
                var hash = Mix(Sum(other), Sum(third));
                CopyTwice(same, same, third);
                hash = Mix(Mix(hash, Sum(same)), Sum(third));
                CopyTwice(same, third, same);
                return Mix(Mix(hash, Sum(same)), Sum(third));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int CopyTwiceSpans(ReadOnlySpan<int> source, Span<int> first, Span<int> second)
            {
                var value = -1;
                for (var i = 0; i < source.Length; i++)
                {
                    value = source[i];
                    first[i] = value + 1;
                    second[i] = value + 2;
                }
                return value;
            }

            private static int CopyBeforeSpanStore(int size)
            {
                var hash = 1;
                for (var distance = -5; distance <= 5; distance++)
                {
                    int[] data = Ints(size + 12, 3), other = new int[size];
                    hash = Mix(hash, CopyTwiceSpans(data.AsSpan(5, size), data.AsSpan(5 + distance, size), other));
                    hash = Mix(Mix(hash, Sum(data)), Sum(other));
                    hash = Mix(hash, CopyTwiceSpans(data.AsSpan(5, size), other, data.AsSpan(5 + distance, size)));
                    hash = Mix(Mix(hash, Sum(data)), Sum(other));
                }
                return hash;
            }

            private static int PastTheEnd(int size)
            {
                var target = new int[size + 2];
                try
                {
                    Map(Ints(size + 3, 5), target.AsSpan(1, size), 2);
                }
                catch (IndexOutOfRangeException)
                {
                    return Sum(target);
                }
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Fill(ReadOnlySpan<int> source, Span<int> target)
            {
                for (var i = 0; i < target.Length; i++) target[i] = source[i] - 4;
            }

            private static int PastTheSource(int size)
            {
                var target = new int[size + 6];
                try
                {
                    Fill(Ints(size, 5), target);
                }
                catch (IndexOutOfRangeException)
                {
                    return Sum(target);
                }
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnsignedMap(ReadOnlySpan<uint> source, Span<uint> target)
            {
                for (var i = 0; i < source.Length; i++) target[i] = (source[i] >> 3) + source[i] * 5u;
                var hash = 0;
                foreach (var value in target) hash = Mix(hash, (int)value);
                return hash;
            }

            private static int Unsigned(int size) =>
                UnsignedMap(MemoryMarshal.Cast<int, uint>(Ints(size, 77)), new uint[size]);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void LongMap(ReadOnlySpan<long> source, Span<long> target)
            {
                for (var i = 0; i < source.Length; i++) target[i] = source[i] * 7L - (source[i] >> 2);
            }

            private static int Longs(int size)
            {
                var hash = 1;
                for (var distance = -3; distance <= 3; distance++)
                {
                    var data = new long[size + 8];
                    for (var i = 0; i < data.Length; i++) data[i] = i * 0x9E3779B97F4A7C1L;
                    LongMap(data.AsSpan(3, size), data.AsSpan(3 + distance, size));
                    foreach (var value in data) hash = Mix(hash, (int)(value ^ (value >> 32)));
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void FloatMap(ReadOnlySpan<float> source, Span<float> target, float scale)
            {
                for (var i = 0; i < source.Length; i++) target[i] = source[i] * scale + 0.5f;
            }

            private static int Floats(int size)
            {
                var hash = 1;
                for (var distance = -5; distance <= 5; distance++)
                {
                    var data = new float[size + 12];
                    for (var i = 0; i < data.Length; i++) data[i] = i * 1.25f - 3f;
                    FloatMap(data.AsSpan(5, size), data.AsSpan(5 + distance, size), 1.5f);
                    foreach (var value in data) hash = Mix(hash, BitConverter.SingleToInt32Bits(value));
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void DoubleMap(ReadOnlySpan<double> source, double[] target)
            {
                for (var i = 0; i < source.Length; i++) target[i] = source[i] / 3.0 - source[i];
            }

            private static int Doubles(int size)
            {
                var data = new double[size + 4];
                for (var i = 0; i < data.Length; i++) data[i] = i * 0.75 - 1.5;
                var hash = 1;
                for (var start = 0; start <= 3; start++)
                {
                    DoubleMap(data.AsSpan(start, size), data);
                    foreach (var value in data)
                    {
                        var bits = BitConverter.DoubleToInt64Bits(value);
                        hash = Mix(hash, (int)(bits ^ (bits >> 32)));
                    }
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Stencil(ReadOnlySpan<int> source, Span<int> target)
            {
                for (var i = 1; i < source.Length - 1; i++) target[i] = source[i - 1] + source[i] * 2 - source[i + 1];
            }

            private static int Stencils(int size)
            {
                var hash = 1;
                for (var distance = -7; distance <= 7; distance++)
                {
                    var data = Ints(size + 18, 13);
                    Stencil(data.AsSpan(8, size + 2), data.AsSpan(8 + distance, size + 2));
                    hash = Mix(hash, Sum(data));
                }
                return hash;
            }

            // The copy keeps the last element as it was read, the counter's copy the last counter.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoreAndKeep(ReadOnlySpan<int> source, Span<int> target)
            {
                int last = -7, at = -9;
                for (var i = 0; i < source.Length; i++)
                {
                    at = i;
                    last = source[i];
                    target[at] = last * 5;
                }
                return Mix(last, at);
            }

            private static int LastCopy(int size)
            {
                int[] data = Ints(size, 3), other = new int[size];
                var hash = Mix(StoreAndKeep(data, other), Sum(other));
                return Mix(Mix(hash, StoreAndKeep(data, data)), Sum(data));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Fills(int size)
            {
                Span<int> values = new int[size + 1];
                for (var i = 0; i < values.Length; i++) values[i] = i * 3 - 1;
                var hash = Sum(values);
                for (var i = 0; i < values.Length; i++) values[i] = size;
                return Mix(hash, Sum(values));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Stack(int size)
            {
                Span<int> source = stackalloc int[24], target = stackalloc int[24];
                for (var i = 0; i < source.Length; i++) source[i] = i * i;
                target.Clear();
                Map(source[..size], target[1..], 4);
                Map(target[..size], source[2..], 2);
                return Mix(Sum(source), Sum(target));
            }

            private static int Empty(int size)
            {
                Map(default, default, size);
                Map(default, new int[size], size);
                try
                {
                    Map(Ints(size, 2), default, size);
                }
                catch (IndexOutOfRangeException)
                {
                    return 1;
                }
                return 0;
            }

            // The fold reads an element the next iteration's store wrote or will write.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FoldAhead(int[] source, int[] target)
            {
                var sum = 0;
                for (var i = 1; i < source.Length - 1; i++)
                {
                    target[i] = i * 2;
                    sum += source[i + 1] - 1;
                    sum ^= 0;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FoldBehind(int[] source, int[] target)
            {
                var sum = 0;
                for (var i = 1; i < source.Length - 1; i++)
                {
                    target[i] = i * 2;
                    sum += source[i - 1] - 1;
                }
                return sum;
            }

            private static int FoldAtAnotherOffset(int size)
            {
                int[] first = Ints(size + 2, 3), second = Ints(size + 2, 5);
                var hash = Mix(FoldAhead(first, second), FoldBehind(first, second));
                return Mix(Mix(hash, FoldAhead(first, first)), FoldBehind(second, second));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int UnsafeStores(int size)
            {
                int[] data = Ints(size + 4, 3), other = new int[size + 4];
                ref var third = ref data[2];
                ref var target = ref other[1];
                for (var i = 0; i < size; i++) Unsafe.Add(ref target, i + 1) = Unsafe.Add(ref third, i - 2) * 3;
                for (var i = 0; i < size; i++) Unsafe.Add(ref third, (nint)i) = Unsafe.Add(ref third, (nint)(i - 1)) + 1;
                return Mix(Sum(data), Sum(other));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StoreThenFold(Span<int> values)
            {
                var sum = 0;
                for (var i = 0; i < values.Length; i++)
                {
                    values[i] = values[i] + 1;
                    sum += values[i] * 3;
                }
                return sum;
            }

            private static int ReadsWritten(int size)
            {
                var data = Ints(size, 3);
                return Mix(StoreThenFold(data), Sum(data));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void From(ReadOnlySpan<int> source, Span<int> target, int start)
            {
                for (var i = start; i < source.Length; i++) target[i] = source[i] + 1;
            }

            private static int BeforeTheStart(int size)
            {
                var target = new int[size];
                try
                {
                    From(Ints(size, 3), target, size % 3 - 1);
                }
                catch (IndexOutOfRangeException)
                {
                    return -Sum(target) - 5;
                }
                return Sum(target);
            }

            // The spans' lengths are constants, which their index checks read.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FixedLengths(int size)
            {
                Span<int> target = stackalloc int[23];
                ReadOnlySpan<int> source = Ints(30, size + 2).AsSpan(1, 23);
                for (var i = 0; i < target.Length; i++) target[i] = source[i] * 3 + size;
                for (var i = size; i < 23; i++) target[i] ^= source[i];
                return Sum(target);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void PastTen(int[] source, int[] target, int size)
            {
                ReadOnlySpan<int> ten = source.AsSpan(0, 10);
                for (var i = 0; i < size; i++) target[i] = ten[i] + 1;
            }

            private static int PastAFixedLength(int size)
            {
                var target = new int[size];
                try
                {
                    PastTen(Ints(30, 3), target, size);
                }
                catch (IndexOutOfRangeException)
                {
                    return -Sum(target) - 5;
                }
                return Sum(target);
            }

            private static int Sum(ReadOnlySpan<int> values)
            {
                var total = 0;
                foreach (var value in values) total = total * 31 + value;
                return total;
            }

            private static int[] Ints(int size, int seed)
            {
                var data = new int[size];
                for (var index = 0; index < size; index++) data[index] = index * seed * 7919 - 1000;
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
    public void LoopsThatStoreThroughSpansMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "SpanStoreVectorizationCorpus" + optimization,
            "NetWasm.Correctness.SpanStores",
            Source,
            [.. Enumerable.Range(0, 28)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });

    // Each loop has its vector form but one: FoldAhead folds twice into one local.
    [Fact]
    public void LoopsThatStoreThroughSpansRunAsVectorsAtO3()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("SpanStoreVectorization", Source);

        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.SpanStores.EntryPoint", "Run", [],
            Optimization: FinalWasmOptimization.O3));

        Assert.Equal(
            [
                "Both", "Compound", "CopyTwice", "CopyTwiceSpans", "DoubleMap", "Fill", "Fills", "FixedLengths", "FloatMap", "FoldBehind", "FoldThenSpanStore",
                "FoldThenStore", "From", "InPlace", "Ints", "LongMap", "Map", "MapFromArray", "MapToArray", "PastTen", "SpanToArray", "Stack", "Stencil",
                "StoreAndKeep", "StoreThenFold", "UnsafeStores", "UnsignedMap",
            ],
            result.Program.Methods.Values
                .Where(static method => method.Method.DeclaringType.FullName == "NetWasm.Correctness.SpanStores.EntryPoint" &&
                    method.Body.Instructions.Any(static instruction => instruction.Operand is CilOperand.MethodInstance
                    {
                        Value: { DeclaringType.FullName: "System.Runtime.Intrinsics.Vector128", Definition.Name: "StoreUnsafe" },
                    }))
                .Select(static method => method.Method.Definition.Name)
                .Order(StringComparer.Ordinal));
    }
}
