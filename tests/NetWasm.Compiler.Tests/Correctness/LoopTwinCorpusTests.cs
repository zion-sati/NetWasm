// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Span loops whose copy without null checks leaves its original to the method's loop twin (LoopTwins) at the speed
// presets, and their neighbours that keep it in place, give desktop's results: the copy for ordinary spans, the twin's
// checked loop where a span's reference is 0 with elements (NullReferenceException at the first read, as O0 and desktop
// throw), an empty span, a loop after a store (its original stays in place), a generic method, a struct's method, and
// Span.IndexerBench's CoveredIndex3, whose loop also reads two fixed elements, which the copy reads unchecked too.
public sealed class LoopTwinCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void LoopsWithTwinsGiveDesktopsResults() =>
        runner.Run(new(
            "LoopTwinCorpus",
            "NetWasm.Correctness.LoopTwins",
            Source,
            [0, 1, 2, 3, 4, 5, 6, 7, 8, 9])
        {
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
            using System;
            using System.Runtime.CompilerServices;
            using System.Runtime.InteropServices;

            namespace NetWasm.Correctness.LoopTwins;

            public sealed class Sink
            {
                public int Value;
            }

            public struct Holder
            {
                public byte[] Data;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public int Sum()
                {
                    var span = Data.AsSpan();
                    var total = 0;
                    for (var index = 0; index < span.Length; index++) total += span[index];
                    return total;
                }
            }

            public static class EntryPoint
            {
                private static readonly byte[] Bytes = Fill(64);

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static byte Indexer(Span<byte> data, Sink sink)
                {
                    byte x = 0;
                    for (var index = 0; index < data.Length; index++)
                    {
                        x ^= data[index];
                        sink.Value = index;
                    }
                    return x;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Covered(Span<byte> data, Sink sink)
                {
                    var y = data[50];
                    var x = 0;
                    for (var index = 0; index < data.Length; index++)
                    {
                        x += data[index];
                        if (data[25] == 26) sink.Value++;
                    }
                    return x * 1000 + y;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static byte CoveredIndex3(Span<byte> data, int start, int end)
                {
                    byte x = 0;
                    byte y = 0;
                    byte z = 0;
                    for (var idx = start; idx < end; idx++)
                    {
                        x ^= data[idx];
                        if (idx != 100)
                        {
                            y ^= data[50];
                            z ^= data[25];
                        }
                    }
                    return (byte)(z ^ y ^ x ^ y ^ z);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int AfterStore(Span<byte> data, Sink sink)
                {
                    sink.Value = 5;
                    var x = 0;
                    for (var index = 0; index < data.Length; index++) x += data[index] * sink.Value;
                    return x;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static int Count<T>(ReadOnlySpan<T> data, T value) where T : IEquatable<T>
                {
                    var count = 0;
                    for (var index = 0; index < data.Length; index++)
                    {
                        if (data[index].Equals(value)) count++;
                    }
                    return count;
                }

                public static int Run(int input)
                {
                    var sink = new Sink();
                    try
                    {
                        return input switch
                        {
                            0 => Indexer(Bytes, sink) * 100 + sink.Value,
                            1 => Covered(Bytes, sink) + sink.Value * 1000000,
                            2 => Indexer(MemoryMarshal.CreateSpan(ref Unsafe.NullRef<byte>(), 4), sink),
                            3 => Indexer(default, sink) + Covered(new byte[64], sink) + sink.Value,
                            4 => AfterStore(Bytes, sink),
                            5 => Count<int>(new[] { 1, 2, 3, 2, 2, 5 }, 2) * 10 + Count<int>(default, 1),
                            6 => new Holder { Data = Bytes }.Sum(),
                            8 => CoveredIndex3(Bytes, 0, Bytes.Length) * 1000 + CoveredIndex3(Bytes, 3, 40) +
                                CoveredIndex3(Bytes, 0, 20) * 7,
                            9 => CoveredIndex3(MemoryMarshal.CreateSpan(ref Unsafe.NullRef<byte>(), 64), 0, 64),
                            _ => Covered(MemoryMarshal.CreateSpan(ref Unsafe.NullRef<byte>(), 64), sink),
                        };
                    }
                    catch (NullReferenceException)
                    {
                        return -1000 - sink.Value;
                    }
                    catch (IndexOutOfRangeException)
                    {
                        return -2000 - sink.Value;
                    }
                }

                private static byte[] Fill(int length)
                {
                    var bytes = new byte[length];
                    for (var index = 0; index < length; index++) bytes[index] = (byte)(index * 7 + 1);
                    return bytes;
                }

                public static int Trace() => 0;
            }
            """;
}
