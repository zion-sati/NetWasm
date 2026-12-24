// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Struct locals that only carry one value to the read after their store, as an inlined constructor that assigns
// `this` whole leaves its newobj's temporary (StructTemporaryForwarder): a value returned, a value passed to a call,
// a struct holding references across allocations, a constructor whose value throws, and Matrix4x4's and Matrix3x2's
// constructors from scalars run as desktop .NET does, at every preset and on both targets.
public sealed class StructTemporaryCompilationTests(CorrectnessTestRunner runner)
{
    public static TheoryData<string, FinalWasmOptimization> Cases
    {
        get
        {
            var data = new TheoryData<string, FinalWasmOptimization>();
            foreach (var name in Programs.Keys)
            {
                foreach (var optimization in new[]
                {
                    FinalWasmOptimization.None, FinalWasmOptimization.O1, FinalWasmOptimization.O3, FinalWasmOptimization.Oz,
                })
                {
                    data.Add(name, optimization);
                }
            }
            return data;
        }
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void CarriedTemporariesRunAsDesktopDoes(string name, FinalWasmOptimization optimization) =>
        runner.Run(new("StructTemporary" + name + optimization, "StructTemporaries", Prelude + Programs[name], [0, 3, 7])
        {
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
            ExecuteWasm64 = true,
        });

    private const string Prelude = """
        using System;
        using System.Numerics;
        using System.Runtime.CompilerServices;
        namespace StructTemporaries;

        public struct Quad
        {
            public long A, B, C, D;

            public Quad(long a, long b, long c, long d) => this = Create(a, b, c, d);

            public static Quad Create(long a, long b, long c, long d)
            {
                Quad quad;
                quad.A = a;
                quad.B = b * 3;
                quad.C = c - a;
                quad.D = d ^ b;
                return quad;
            }

            public readonly long Hash => unchecked(((A * 31 + B) * 31 + C) * 31 + D);
        }

        public struct Named
        {
            public string Name;
            public object Box;
            public int Count;

            public Named(string name, object box, int count) => this = Create(name, box, count);

            public static Named Create(string name, object box, int count)
            {
                Named named;
                named.Name = name;
                named.Box = box;
                named.Count = count;
                return named;
            }
        }

        public struct Checked
        {
            public int Value, Twice;

            public Checked(int value, int divisor) => this = new Checked { Value = 100 / divisor, Twice = value * 2 };
        }

        public static partial class EntryPoint
        {
            public static int Trace() => 0;

            private static int Mix(int hash, float value) => unchecked(hash * 31 + BitConverter.SingleToInt32Bits(value));
        }

        """;

    private static readonly Dictionary<string, string> Programs = new()
    {
        ["Returned"] = """
            public static partial class EntryPoint
            {
                private static Quad Make(int seed) => new(seed, seed + 1, seed * 5, seed - 7);

                public static int Run(int input) => unchecked((int)(Make(input).Hash ^ Make(input + 2).Hash * 3));
            }
            """,
        ["Passed"] = """
            public static partial class EntryPoint
            {
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long Take(Quad quad, int scale) => quad.Hash * scale;

                public static int Run(int input) =>
                    unchecked((int)(Take(new Quad(input, 2, 3, input + 4), 3) + Take(new Quad(1, input, input, 9), 5)));
            }
            """,
        ["References"] = """
            public static partial class EntryPoint
            {
                // Its own function, so its body is the constructor's temporary carried to the return.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Named Make(string name, object box, int count) => new(name, box, count);

                public static int Run(int input)
                {
                    var total = 0;
                    var kept = new Named[8];
                    for (var round = 0; round < 64; round++)
                    {
                        var seed = input + round;
                        var named = Make("item" + seed, new int[seed + 1], seed);
                        kept[round % kept.Length] = named;
                        // Garbage between the construction and the reads.
                        var garbage = new byte[256 + round];
                        total = unchecked(total * 7 + named.Name.Length + ((int[])named.Box).Length + named.Count + garbage.Length);
                    }
                    foreach (var named in kept)
                    {
                        total = unchecked(total * 3 + named.Name[^1] + named.Name.Length + ((int[])named.Box).Length);
                    }
                    return total;
                }
            }
            """,
        ["Throws"] = """
            public static partial class EntryPoint
            {
                private static Checked Make(int value, int divisor) => new(value, divisor);

                public static int Run(int input)
                {
                    var result = Make(input, input + 1).Value + Make(input, 3).Twice;
                    try
                    {
                        result += Make(input, input - input).Twice;
                    }
                    catch (DivideByZeroException)
                    {
                        result += 1000;
                    }
                    return result;
                }
            }
            """,
        ["Matrices"] = """
            public static partial class EntryPoint
            {
                private static int Hash(Matrix4x4 m)
                {
                    var hash = 17;
                    foreach (var value in new[] { m.M11, m.M12, m.M13, m.M14, m.M21, m.M22, m.M23, m.M24,
                        m.M31, m.M32, m.M33, m.M34, m.M41, m.M42, m.M43, m.M44 })
                    {
                        hash = Mix(hash, value);
                    }
                    return hash;
                }

                private static int Hash(Matrix3x2 m)
                {
                    var hash = 19;
                    foreach (var value in new[] { m.M11, m.M12, m.M21, m.M22, m.M31, m.M32 })
                    {
                        hash = Mix(hash, value);
                    }
                    return hash;
                }

                private static Matrix4x4 Scalars() => new(1.1f, 1.2f, 1.3f, 1.4f, 2.1f, 2.2f, 2.3f, 2.4f, 3.1f, 3.2f, 3.3f, 3.4f,
                    4.1f, 4.2f, 4.3f, 4.4f);

                private static Matrix4x4 FromSeed(int seed) => new(seed, 2, 3, 4, 5, seed, 7, 8, 9, 10, seed, 12, 13, 14, 15, seed);

                public static int Run(int input) => unchecked(Hash(Scalars()) ^ Hash(FromSeed(input)) * 3 ^
                    Hash(new Matrix4x4(new Matrix3x2(1, 2, 3, 4, 5, input))) * 5 ^ Hash(new Matrix3x2(input, 2, 3, 4, 5, 6)) * 7);
            }
            """,
    };
}
