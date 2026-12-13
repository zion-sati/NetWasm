// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Constant vectors and vector shuffles whose indices are constants, against desktop .NET: every lane width, signed and
// unsigned, of integer and floating vectors; indices past the last lane, negative and wide enough to wrap a narrower
// lane; one index for every lane; ShuffleNative with indices in range; a sorting network's exchange inlined from a
// helper; a shuffle at the join of two arms that each make constant indices, and one inside a try; constants of every
// element type as masks and operands, by element and broadcast, NaN, negative zero and infinities among them. Each
// case returns a hash of its lanes.
public sealed class ConstantVectorCorpusTests(CorrectnessTestRunner runner)
{
    private const int Entries = 15;

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ConstantVectorsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "ConstantVectorCorpus",
            "NetWasm.Correctness.ConstantVector",
            Source,
            [.. Enumerable.Range(0, Entries * 3)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });

    // A Create of constants becomes one constant vector at every level. A shuffle right after its constant indices becomes
    // one constant shuffle, and so do the three of a sorting network whose exchange helper takes its indices as a
    // parameter, once the helper is inlined (O1 and up); one at the join of two arms keeps its call, as its indices are
    // not one sequence.
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void ConstantIndicesBecomeOneShuffle(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ConstantVectorShape", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "NetWasm.Correctness.ConstantVector.EntryPoint", "Run", [],
            Optimization: optimization));

        Assert.Equal(1, Count(result, "Masked", CilOperation.LoadVector128));
        Assert.Equal(1, Count(result, "Scaled", CilOperation.LoadVector128));
        Assert.True(Count(result, "Pairs", CilOperation.ShuffleConstant) > 0);
        Assert.Equal(0, Count(result, "Pairs", CilOperation.Call));
        Assert.Equal(0, Count(result, "Pairs", CilOperation.LoadVector128));
        Assert.Equal(0, Count(result, "Joined", CilOperation.ShuffleConstant));
        Assert.Equal(optimization == FinalWasmOptimization.O0 ? 0 : 3, Count(result, "Network", CilOperation.ShuffleConstant));
    }

    private static int Count(CompilationResult result, string name, CilOperation operation) =>
        result.Program.Methods.Values
            .Where(method => method.Method.DeclaringType.FullName == "NetWasm.Correctness.ConstantVector.EntryPoint" &&
                method.Method.Definition.Name == name)
            .Sum(method => method.Body.Instructions.Count(instruction => instruction.Operation == operation));

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Runtime.Intrinsics;

        namespace NetWasm.Correctness.ConstantVector;

        public static class EntryPoint
        {
            private static int Hash<T>(Vector128<T> vector)
            {
                var bytes = vector.AsByte();
                var hash = 17;
                for (var index = 0; index < 16; index++) hash = unchecked(hash * 31 + bytes.GetElement(index));
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Vector128<int> Pairs(Vector128<int> vector) => Vector128.Shuffle(vector, Vector128.Create(1, 0, 3, 2));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Vector128<int> Joined(Vector128<int> vector, bool reversed) =>
                Vector128.Shuffle(vector, reversed ? Vector128.Create(3, 2, 1, 0) : Vector128.Create(0, 0, 2, 2));

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static Vector128<int> Exchange(Vector128<int> vector, Vector128<int> indices, Vector128<int> mask)
            {
                var swapped = Vector128.Shuffle(vector, indices);
                var low = Vector128.Min(vector, swapped);
                var high = Vector128.Max(vector, swapped);
                return Vector128.ConditionalSelect(mask, high, low);
            }

            // A sorting network of four lanes.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Vector128<int> Network(Vector128<int> vector)
            {
                vector = Exchange(vector, Vector128.Create(1, 0, 3, 2), Vector128.Create(0, -1, 0, -1));
                vector = Exchange(vector, Vector128.Create(3, 2, 1, 0), Vector128.Create(0, 0, -1, -1));
                return Exchange(vector, Vector128.Create(1, 0, 3, 2), Vector128.Create(0, -1, 0, -1));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Vector128<int> Masked(Vector128<int> vector) => vector & Vector128.Create(0xff, -1, 0, 0x7fffffff);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Vector128<float> Scaled(Vector128<float> vector) => vector * Vector128.Create(0.5f, -2f, -0f, 1e30f);

            private static int Guarded(Vector128<long> vector)
            {
                try
                {
                    return Hash(Vector128.Shuffle(vector, Vector128.Create(1L, 0L)));
                }
                finally
                {
                    vector = Vector128<long>.Zero;
                }
            }

            public static int Run(int input)
            {
                var seed = input / Entries + 1;
                var ints = Vector128.Create(seed * 7919, -seed * 104729, seed * 31, int.MinValue + seed);
                var shorts = Vector128.Create((short)seed, (short)-seed, (short)(seed * 3), short.MaxValue, short.MinValue,
                    (short)(seed * 5), (short)7, (short)-7);
                var bytes = Vector128.Create((byte)seed, (byte)(seed * 3), 5, 7, 11, 13, 17, 19, 23, 29, 31, 37, 41, 43, 47, 255);
                var longs = Vector128.Create(seed * 0x1_0000_0001L, long.MinValue + seed);
                return (input % Entries) switch
                {
                    0 => Hash(Pairs(ints)),
                    1 => Hash(Vector128.Shuffle(ints, Vector128.Create(4, -1, 0, 3))),
                    2 => Hash(Vector128.Shuffle(ints.AsUInt32(), Vector128.Create(3u, uint.MaxValue, 1u, 0u))),
                    3 => Hash(Vector128.Shuffle(shorts, Vector128.Create((short)7, 6, 5, 4, 8, -1, 1, 0))) ^
                        Hash(Vector128.Shuffle(shorts.AsUInt16(), Vector128.Create((ushort)1, 0, 3, 2, 5, 4, 7, 65535))),
                    4 => Hash(Vector128.Shuffle(bytes, Vector128.Create((byte)15, 14, 13, 12, 11, 10, 9, 8, 7, 6, 5, 4, 3, 2, 1, 16))) ^
                        Hash(Vector128.Shuffle(bytes.AsSByte(), Vector128.Create((sbyte)0, -1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, -128))),
                    5 => Hash(Vector128.Shuffle(longs, Vector128.Create(1L, 0L))) ^
                        Hash(Vector128.Shuffle(longs.AsUInt64(), Vector128.Create(2ul, 0ul))) ^
                        Hash(Vector128.Shuffle(longs, Vector128.Create(-1L, 1L))),
                    6 => Hash(Vector128.Shuffle(ints.AsSingle(), Vector128.Create(2, 3, 0, 1))) ^
                        Hash(Vector128.Shuffle(longs.AsDouble(), Vector128.Create(1L, 0L))),
                    7 => Hash(Vector128.Shuffle(ints, Vector128.Create(2))) ^ Hash(Vector128.Shuffle(longs, Vector128.Create(1L))) ^
                        Hash(Vector128.Shuffle(bytes, Vector128.Create((byte)200))),
                    8 => Hash(Vector128.ShuffleNative(ints, Vector128.Create(3, 1, 2, 0))) ^
                        Hash(Vector128.ShuffleNative(bytes, Vector128.Create((byte)0, 2, 4, 6, 8, 10, 12, 14, 1, 3, 5, 7, 9, 11, 13, 15))),
                    9 => Hash(Network(ints)),
                    10 => Hash(Joined(ints, (input & 1) == 0)),
                    11 => Guarded(longs),
                    12 => Hash(Vector128.Shuffle(ints, Vector128.Create(0, 1, 2, 3))) ^ Hash(Vector128.Shuffle(ints.AsInt64(), Vector128.Create(0L, 0L))),
                    13 => Hash(Masked(ints)) ^
                        Hash(bytes + Vector128.Create((byte)1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 255)) ^
                        Hash(bytes.AsSByte() - Vector128.Create((sbyte)-128)) ^
                        Hash(shorts * Vector128.Create((short)-1, 2, -3, 4, short.MinValue, short.MaxValue, 0, 1)) ^
                        Hash(shorts.AsUInt16() + Vector128.Create((ushort)65535)) ^
                        Hash(ints.AsUInt32() ^ Vector128.Create(uint.MaxValue, 0u, 0x80000000u, 1u)) ^
                        Hash(longs ^ Vector128.Create(-1L, 0x0102030405060708L)) ^
                        Hash(longs.AsUInt64() + Vector128.Create(1ul, uint.MaxValue)) ^
                        Hash(longs + Vector128.Create(-2L)),
                    _ => Hash(Scaled(Vector128.ConvertToSingle(ints))) ^
                        Hash(Vector128.Create(1.5f, -0f, float.NaN, float.NegativeInfinity).AsInt32() ^ ints) ^
                        Hash(Vector128.ConvertToSingle(ints) + Vector128.Create(0.25f)) ^
                        Hash(longs.AsDouble() * Vector128.Create(2.5, -0.5)) ^
                        Hash(Vector128.Create(double.Epsilon, double.PositiveInfinity).AsInt64() + longs) ^
                        Hash(Vector128.Create(-1e300).AsInt64() ^ longs),
                };
            }

            private const int Entries = 15;

            public static int Trace() => 0;
        }
        """;
}
