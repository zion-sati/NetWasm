// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Copies of a length the code fixes (KnownLengthMemmoveRewriter) between freshly allocated arrays, slices of one array
// that overlap either way, stack memory and a span a literal fills, with allocations between a span's making and its
// copy so a moving collector relocates what the spans point into; and copies of structs that hold references, which
// keep their own path. At every level, as desktop .NET runs them.
public sealed class KnownLengthCopyCorpusTests(CorrectnessTestRunner runner)
{
    public static TheoryData<FinalWasmOptimization> Levels =>
    [
        FinalWasmOptimization.O0, FinalWasmOptimization.O1, FinalWasmOptimization.Oz, FinalWasmOptimization.O3,
    ];

    [Theory]
    [MemberData(nameof(Levels))]
    public void KnownLengthCopiesRunAsDesktopDoes(FinalWasmOptimization optimization) =>
        runner.Run(new("KnownLengthCopy" + optimization, "KnownLengthCopy", Source, [.. Enumerable.Range(0, 6)])
        {
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
        });

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;
        namespace KnownLengthCopy;

        public struct Pair
        {
            public long First;
            public long Second;
        }

        public struct Named
        {
            public string Name;
            public int Value;
        }

        public static class EntryPoint
        {
            public static int RunDesktop(int input) => Run(input);
            public static int Trace() => 0;

            private static object? s_keep;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Churn(int count)
            {
                for (var i = 0; i < count; i++) s_keep = new int[i % 7 + 1];
            }

            private static byte[] Bytes(int length, int seed)
            {
                var bytes = new byte[length];
                for (var i = 0; i < length; i++) bytes[i] = (byte)(i * 7 + seed);
                return bytes;
            }

            private static int Hash(ReadOnlySpan<byte> bytes)
            {
                var hash = 17;
                foreach (var value in bytes) hash = unchecked(hash * 31 + value);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Arrays(int round)
            {
                var total = 0;
                var source = Bytes(200, round);
                var destination = Bytes(200, round + 1);
                var from = source.AsSpan(0, 16);
                Churn(round + 3);
                from.CopyTo(destination);
                total = total * 31 + Hash(destination);
                var wide = source.AsSpan(3, 128);
                Churn(2);
                wide.CopyTo(destination.AsSpan(1));
                total = total * 31 + Hash(destination);
                source.AsSpan(0, 3).CopyTo(destination);
                source.AsSpan(0, 129).CopyTo(destination.AsSpan(2));
                total = total * 31 + Hash(destination);
                var ints = new int[40];
                for (var i = 0; i < ints.Length; i++) ints[i] = i * round + 1;
                var copied = new int[40];
                var slice = ints.AsSpan(4, 8);
                Churn(4);
                slice.CopyTo(copied);
                total = total * 31 + Hash(MemoryMarshal.AsBytes(copied.AsSpan()));
                var pairs = new Pair[6];
                for (var i = 0; i < pairs.Length; i++) pairs[i] = new Pair { First = i + round, Second = -i };
                var pairCopy = new Pair[6];
                pairs.AsSpan(0, 4).CopyTo(pairCopy);
                total = total * 31 + Hash(MemoryMarshal.AsBytes(pairCopy.AsSpan()));
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Overlaps(int round)
            {
                var total = 0;
                foreach (var shift in new[] { 1, 5 })
                {
                    var forward = Bytes(160, round);
                    var low = forward.AsSpan(0, 64);
                    Churn(3);
                    low.CopyTo(forward.AsSpan(shift));
                    total = total * 31 + Hash(forward);
                    var backward = Bytes(160, round);
                    var high = backward.AsSpan(shift, 33);
                    Churn(3);
                    high.CopyTo(backward);
                    total = total * 31 + Hash(backward);
                }
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Literals(int round)
            {
                var total = 0;
                Span<char> stack = stackalloc char[16];
                var copied = "true".TryCopyTo(stack);
                Churn(round + 2);
                total = total * 31 + Hash(MemoryMarshal.AsBytes(stack)) + (copied ? 1 : 0);
                var chars = new char[20];
                var span = chars.AsSpan(round % 3);
                Churn(5);
                "content-type".CopyTo(span);
                total = total * 31 + Hash(MemoryMarshal.AsBytes(chars.AsSpan()));
                total = total * 31 + ("abcdefgh".TryCopyTo(chars.AsSpan(0, 4)) ? 1 : 2);
                return total;
            }

            // Structs with a reference copy through the write-barrier path, as before.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int References(int round)
            {
                var named = new Named[8];
                for (var i = 0; i < named.Length; i++) named[i] = new Named { Name = new string('n', i + round), Value = i };
                var copy = new Named[8];
                var from = named.AsSpan(2, 4);
                Churn(round + 6);
                from.CopyTo(copy);
                GC.Collect();
                var total = 0;
                foreach (var item in copy) total = total * 31 + (item.Name?.Length ?? -1) * 7 + item.Value;
                return total;
            }

            public static int Run(int input)
            {
                var total = 0;
                for (var round = 0; round <= input; round++)
                {
                    total = total * 31 + Arrays(round);
                    total = total * 31 + Overlaps(round);
                    total = total * 31 + Literals(round);
                    total = total * 31 + References(round);
                }
                return total;
            }
        }
        """;
}
