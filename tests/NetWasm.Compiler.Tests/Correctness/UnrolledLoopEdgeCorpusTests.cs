// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// A loop over an array runs four elements a group without checking their indexes, and keeps that through the whole-program
// rounds that prove its method again. Here each such loop meets the edges of its array, for every length from 0 to 9: a start
// that is not 0, a bound that is not the array's length, up to int.MaxValue and down to int.MinValue, a store, a missing
// array. What the loop had done and the exception it throws match desktop.
public sealed class UnrolledLoopEdgeCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.UnrolledLoopEdges;

        public struct Pair { public int A; public long B; }

        public static class EntryPoint
        {
            private static long reached;

            public static int Run(int input)
            {
                var hash = 17L;
                for (var length = 0; length <= 9; length++)
                {
                    var data = Data(length);
                    hash = unchecked(hash * 31 + input switch
                    {
                        0 => Guard(() => Whole(data)),
                        1 => Guard(() => Each(data)),
                        2 => Guard(() => FromTwo(data)),
                        3 => Bounds(length, bound => ToBound(data, bound)),
                        4 => Bounds(length, bound => FromTwoToBound(data, bound)),
                        5 => Guard(() => Scale(data)) * 31 + Whole(data),
                        6 => Bounds(length, bound => ScaleToBound(data, bound)) * 31 + Whole(data),
                        7 => Guard(() => Pairs(Paired(length))),
                        8 => Guard(() => Bytes(Small(length))),
                        9 => Guard(() => Doubles(Wide(length))),
                        10 => Bounds(length, bound => SpanToBound(data, bound)),
                        11 => Bounds(length, bound => Slice(data, bound)),
                        12 => Guard(() => Two(data, Data(9 - length))),
                        13 => Guard(() => Whole(null!)) + Guard(() => ToBound(null!, length)) + Guard(() => Each(null!)),
                        14 => Guard(() => Replaced(data, Data(3))),
                        15 => Guard(() => Nested(data)),
                        16 => Guard(() => Ordered(length % 2 == 0 ? data : null!)),
                        17 => Guard(() => Long(data)) + Bounds(length, bound => Unsigned(data, bound)),
                        18 => Bounds(length, bound => Narrow(data, bound)),
                        19 => Bounds(length, bound => Escaped(data, bound)),
                        20 => Bounds(length, bound => Short(data, bound)),
                        21 => Guard(() => Finally(data)),
                        _ => throw new ArgumentOutOfRangeException(nameof(input)),
                    });
                }
                return (int)(hash ^ (hash >> 32));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static long Whole(int[] a)
            {
                var s = 0L;
                for (var i = 0; i < a.Length; i++) s = s * 3 + a[i];
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Each(int[] a)
            {
                var s = 0L;
                foreach (var x in a) { s = s * 3 + x; s = s * 3 + x + 1; }
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long FromTwo(int[] a)
            {
                var s = 0L;
                for (var i = 2; i < a.Length; i++) s = s * 3 + a[i];
                return s;
            }

            // reached tells how far a loop that throws had come.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ToBound(int[] a, int bound)
            {
                var s = 0L;
                for (var i = 0; i < bound; i++) { s = s * 3 + a[i]; reached = s; }
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long FromTwoToBound(int[] a, int bound)
            {
                var s = 0L;
                for (var i = 2; i < bound; i++) { s = s * 3 + a[i]; reached = s; }
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Scale(int[] a)
            {
                var carry = 1;
                for (var i = 0; i < a.Length; i++) { carry = carry * 3 + a[i]; a[i] = carry; }
                return carry;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long ScaleToBound(int[] a, int bound)
            {
                var carry = 1;
                for (var i = 0; i < bound; i++) { carry = carry * 3 + i; a[i] = carry; }
                return carry;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Pairs(Pair[] a)
            {
                var s = 0L;
                foreach (var x in a) s = s * 3 + x.A * x.B;
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Bytes(byte[] a)
            {
                var s = 0L;
                for (var i = 0; i < a.Length; i++) s = s * 3 + a[i];
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Doubles(double[] a)
            {
                var s = 0.5;
                for (var i = 0; i < a.Length; i++) s = s * 0.75 + a[i];
                return BitConverter.DoubleToInt64Bits(s);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long SpanToBound(ReadOnlySpan<int> a, int bound)
            {
                var s = 0L;
                for (var i = 0; i < bound; i++) { s = s * 3 + a[i]; reached = s; }
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Slice(int[] a, int count)
            {
                var s = 0L;
                foreach (var x in a.AsSpan(0, count)) s = s * 3 + x;
                return s;
            }

            // The first array bounds the loop, and only its own accesses need no check.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Two(int[] a, int[] b)
            {
                var s = 0L;
                for (var i = 0; i < a.Length; i++) { s = s * 3 + a[i]; reached = s; s = s * 3 + b[i]; }
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Replaced(int[] a, int[] shorter)
            {
                var s = 0L;
                for (var i = 0; i < a.Length; i++) { s = s * 3 + a[i]; if (i == 1) a = shorter; }
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Nested(int[] a)
            {
                var s = 0L;
                for (var j = 0; j < a.Length; j++) for (var i = j; i < a.Length; i++) s = s * 3 + a[i] * a[j];
                return s;
            }

            // A missing array throws after the first store and before the second.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Ordered(int[] a)
            {
                var s = 0L;
                reached = 11;
                for (var i = 0; i < a.Length; i++) { reached++; s = s * 3 + a[i]; }
                reached += 100;
                return s + reached;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Long(int[] a)
            {
                var s = 0L;
                for (long i = 0; i < a.Length; i++) s = s * 3 + a[i];
                return s;
            }

            // With fewer than three elements the bound less three is negative, and as unsigned above every index.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Unsigned(int[] a, int start)
            {
                var s = 0L;
                for (var i = start; (uint)i < (uint)(a.Length - 3); i += 4) { s = s * 3 + a[i]; reached = s; s = s * 3 + a[i + 3]; reached = s; }
                return s;
            }

            // The counter wraps at 256 where the bound is above it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Narrow(int[] a, int bound)
            {
                var s = 0L;
                for (byte i = 250; i < 255 && i - 250 < bound; i++) { s = s * 3 + a[(byte)(i + 6)]; reached = s; }
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Escaped(int[] a, int bound)
            {
                var s = 0L;
                for (var i = 0; i < a.Length - 3; i += 4) { s = s * 3 + a[i]; reached = s; if (i == 0) Set(ref i, bound); s = s * 3 + a[i + 3]; reached = s; i = int.Max(i, 0) & 0xFF; }
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Set(ref int value, int to) => value = to;

            // The guard stops one element short of what the group reads.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Short(int[] a, int start)
            {
                var s = 0L;
                for (var i = start; i < a.Length - 2; i += 4) { s = s * 3 + a[i]; reached = s; s = s * 3 + a[i + 3]; reached = s; }
                return s;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Finally(int[] a)
            {
                var (s, i) = (0L, 0);
                try { for (; i < a.Length; i++) s = s * 3 + a[i]; }
                finally { reached = s; s += a[i]; }
                return s;
            }

            private static long Bounds(int length, Func<int, long> run)
            {
                var hash = 7L;
                foreach (var bound in new[] { 0, 1, length - 1, length, length + 1, length + 4, -1, int.MinValue, int.MinValue + 2, int.MaxValue - 1, int.MaxValue })
                {
                    hash = unchecked(hash * 31 + Guard(() => run(bound)));
                }
                return hash;
            }

            private static long Guard(Func<long> run)
            {
                reached = 0;
                try { return run(); }
                catch (IndexOutOfRangeException) { return unchecked(reached * 31 - 2); }
                catch (NullReferenceException) { return unchecked(reached * 31 - 3); }
                catch (ArgumentOutOfRangeException) { return unchecked(reached * 31 - 4); }
            }

            private static int[] Data(int length)
            {
                var data = new int[length];
                for (var i = 0; i < length; i++) data[i] = unchecked(i * 7919 - 1000);
                return data;
            }

            private static Pair[] Paired(int length)
            {
                var data = new Pair[length];
                for (var i = 0; i < length; i++) data[i] = new Pair { A = i * 31 - 77, B = i * 5000000000L + 3 };
                return data;
            }

            private static byte[] Small(int length)
            {
                var data = new byte[length];
                for (var i = 0; i < length; i++) data[i] = (byte)(250 + i);
                return data;
            }

            private static double[] Wide(int length)
            {
                var data = new double[length];
                for (var i = 0; i < length; i++) data[i] = i * 1.25 - 3;
                return data;
            }

            public static int Trace() => 0;
        }
        """;

    [Fact]
    public void UnrolledLoopsMatchDesktopAtTheirArraysEdges() =>
        runner.Run(new("UnrolledLoopEdgeCorpus", "NetWasm.Correctness.UnrolledLoopEdges", Source, [.. Enumerable.Range(0, 22)])
        {
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    // The rounds that follow a method's optimization prove it again, and the group's four reads and the
    // remainder's one stay proven.
    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O1)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void AnUnrolledLoopsReadsStayProven(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("UnrolledLoopEdges" + target + optimization, Source);
        var compiled = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib],
            "NetWasm.Correctness.UnrolledLoopEdges.EntryPoint", "Run", [], Target: target, Optimization: optimization));
        var each = compiled.Program.Methods.Values.Single(static method =>
            method.Method.DeclaringType.FullName == "NetWasm.Correctness.UnrolledLoopEdges.EntryPoint" &&
            method.Method.Definition.Name == "Each" && method.Method.Definition.LoopTwinOf is null).Body;

        Assert.Equal(5, each.ArrayBoundsProof!.AccessOffsets.Count);
        Assert.Equal([1, 2, 3], each.ArrayBoundsProof.IndexOffsets.Values.Select(static index => index.ElementOffset).Where(static offset => offset != 0).Order());
        Assert.True(each.ArrayBoundsProof.Describes(each.Instructions, each.Locals, each.LocalSignatureTypes));
    }
}
