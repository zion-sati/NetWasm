// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Struct temporaries a program uses only as another struct of their size, as Matrix4x4's and Matrix3x2's operators
// leave theirs (views of their Impl), which the optimizer retypes before splitting (StructViewLocalRetyper): each
// operator chain, a user pair of structs built the same way, a cleared local read through a view, a view written and
// then read as the other type, and a struct holding a reference (never retyped) run as desktop .NET does, at every
// preset and on both targets. The values are small integers and halves, so a fused multiply-add gives the same bits.
public sealed class StructViewCompilationTests(CorrectnessTestRunner runner)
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
    public void ViewedTemporariesRunAsDesktopDoes(string name, FinalWasmOptimization optimization) =>
        runner.Run(new("StructView" + name + optimization, "StructViews", Prelude + Programs[name], [0, 3, 7])
        {
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
            ExecuteWasm64 = true,
        });

    private const string Prelude = """
        using System;
        using System.Diagnostics.CodeAnalysis;
        using System.Numerics;
        using System.Runtime.CompilerServices;
        namespace StructViews;

        public static partial class EntryPoint
        {
            public static int Trace() => 0;

            private static int Mix(int hash, float value) => unchecked(hash * 31 + BitConverter.SingleToInt32Bits(value));
        }

        """;

    private static readonly Dictionary<string, string> Programs = new()
    {
        ["Matrix4x4"] = """
            public static partial class EntryPoint
            {
                private static Matrix4x4 Make(int seed) => new(
                    seed, seed + 1, seed + 2, seed + 3,
                    seed - 1, seed * 2, 1, 0,
                    0.5f, seed, seed - 2, 2,
                    3, 0, seed, 1);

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

                // Constant inputs, as the micro benchmarks pass: the optimizer folds these, signed zeros included.
                private static int Constants()
                {
                    var identity = Matrix4x4.Identity;
                    var inverted = Matrix4x4.Invert(identity, out var inverse);
                    var hash = Hash(Matrix4x4.Lerp(default, identity, 0.5f)) ^ Hash(identity * identity) * 3 ^
                        Hash(Matrix4x4.Multiply(identity, identity)) * 5 ^ Hash(identity * 0.5f) * 7 ^
                        Hash(Matrix4x4.Add(identity, identity)) * 11 ^ Hash(Matrix4x4.Subtract(identity, identity)) * 13 ^
                        Hash(Matrix4x4.Negate(identity)) * 17 ^ Hash(inverse) * 19 ^ Hash(Matrix4x4.Transpose(identity)) * 23 ^
                        Hash(new Matrix4x4(1.1f, 1.2f, 1.3f, 1.4f, 2.1f, 2.2f, 2.3f, 2.4f, 3.1f, 3.2f, 3.3f, 3.4f, 4.1f, 4.2f,
                            4.3f, 4.4f)) * 29 ^ Hash(Matrix4x4.CreateScale(2f, 3f, 4f)) * 31 ^
                        Hash(Matrix4x4.CreateTranslation(1f, 2f, 3f)) * 37;
                    return unchecked(hash + (inverted ? 1 : 0) + (identity.IsIdentity ? 2 : 0) + (identity == Matrix4x4.Identity ? 4 : 0) +
                        (identity != default ? 8 : 0));
                }

                public static int Run(int input)
                {
                    var a = Make(input + 1);
                    var b = Make(input - 2);
                    var sum = a + b;
                    var difference = a - b;
                    var product = sum * difference;
                    var negated = -(product * 0.5f);
                    var mixed = Matrix4x4.Lerp(negated, a, 0.25f);
                    var transposed = Matrix4x4.Transpose(mixed);
                    var methods = Matrix4x4.Subtract(Matrix4x4.Add(transposed, a), Matrix4x4.Multiply(b, 2f));
                    var negatedAgain = Matrix4x4.Negate(Matrix4x4.Multiply(methods, a));
                    var compared = (methods == transposed ? 1 : 0) + (sum != difference ? 2 : 0) + (a.Equals(a) ? 4 : 0) +
                        (a.Equals(b) ? 8 : 0);
                    return unchecked(Hash(negatedAgain) ^ Hash(product) * 7 + compared + Constants() * 41);
                }
            }
            """,
        ["Matrix3x2"] = """
            public static partial class EntryPoint
            {
                private static Matrix3x2 Make(int seed) => new(seed, seed + 1, seed - 1, 2, 0.5f, seed);

                private static int Hash(Matrix3x2 m)
                {
                    var hash = 17;
                    foreach (var value in new[] { m.M11, m.M12, m.M21, m.M22, m.M31, m.M32 })
                    {
                        hash = Mix(hash, value);
                    }
                    return hash;
                }

                // Constant inputs, as the micro benchmarks pass: the optimizer folds these, signed zeros included.
                private static int Constants()
                {
                    var identity = Matrix3x2.Identity;
                    var inverted = Matrix3x2.Invert(identity, out var inverse);
                    var hash = Hash(Matrix3x2.Lerp(default, identity, 0.5f)) ^ Hash(identity * identity) * 3 ^
                        Hash(Matrix3x2.Multiply(identity, identity)) * 5 ^ Hash(identity * 0.5f) * 7 ^
                        Hash(Matrix3x2.Add(identity, identity)) * 11 ^ Hash(Matrix3x2.Subtract(identity, identity)) * 13 ^
                        Hash(Matrix3x2.Negate(identity)) * 17 ^ Hash(inverse) * 19 ^
                        Hash(new Matrix3x2(1.1f, 1.2f, 2.1f, 2.2f, 3.1f, 3.2f)) * 23 ^ Hash(Matrix3x2.CreateScale(2f, 3f)) * 29 ^
                        Hash(Matrix3x2.CreateTranslation(1f, 2f)) * 31;
                    return unchecked(hash + (inverted ? 1 : 0) + (identity.IsIdentity ? 2 : 0) + (identity == Matrix3x2.Identity ? 4 : 0) +
                        (identity != default ? 8 : 0));
                }

                public static int Run(int input)
                {
                    var a = Make(input + 1);
                    var b = Make(input - 2);
                    var sum = a + b;
                    var difference = a - b;
                    var product = sum * difference;
                    var negated = -(product * 0.5f);
                    var mixed = Matrix3x2.Lerp(negated, a, 0.25f);
                    var methods = Matrix3x2.Subtract(Matrix3x2.Add(mixed, a), Matrix3x2.Multiply(b, 2f));
                    var negatedAgain = Matrix3x2.Negate(Matrix3x2.Multiply(methods, a));
                    var compared = (methods == mixed ? 1 : 0) + (sum != difference ? 2 : 0) + (a.Equals(a) ? 4 : 0) +
                        (a.Equals(b) ? 8 : 0);
                    return unchecked(Hash(negatedAgain) ^ Hash(product) * 7 + compared + Constants() * 41);
                }
            }
            """,
        ["UserViews"] = """
            public struct Lanes
            {
                public Vector2 Low;
                public Vector2 High;

                public static Lanes operator +(in Lanes left, in Lanes right)
                {
                    Lanes result;
                    result.Low = left.Low + right.Low;
                    result.High = left.High + right.High;
                    return result;
                }

                public static Lanes operator *(in Lanes value, float scale)
                {
                    Lanes result;
                    result.Low = value.Low * scale;
                    result.High = value.High * scale;
                    return result;
                }

                [UnscopedRef]
                public ref Quad AsQuad() => ref Unsafe.As<Lanes, Quad>(ref this);
            }

            public struct Quad
            {
                public float A;
                public float B;
                public float C;
                public float D;

                public Quad(float a, float b, float c, float d)
                {
                    A = a;
                    B = b;
                    C = c;
                    D = d;
                }

                [UnscopedRef]
                public ref Lanes AsLanes() => ref Unsafe.As<Quad, Lanes>(ref this);

                public static Quad operator +(Quad left, Quad right) => (left.AsLanes() + right.AsLanes()).AsQuad();

                public static Quad operator *(Quad value, float scale) => (value.AsLanes() * scale).AsQuad();
            }

            // A reference makes either struct no plain data, so a view between them keeps both types.
            public struct Tagged
            {
                public object Tag;
                public int Value;
            }

            public struct Labeled
            {
                public object Label;
                public int Count;
            }

            public static partial class EntryPoint
            {
                private static int Hash(Quad value) => Mix(Mix(Mix(Mix(17, value.A), value.B), value.C), value.D);

                public static int Run(int input)
                {
                    var p = new Quad(input, input + 1, input - 1, 0.5f);
                    var q = new Quad(2, input, 3, input * 2);
                    var scaled = (p + q + p) * 0.5f;

                    Quad cleared = default;
                    var lanes = Unsafe.As<Quad, Lanes>(ref cleared);

                    Quad written = default;
                    Unsafe.As<Quad, Lanes>(ref written) = scaled.AsLanes() * 2f;
                    var back = Unsafe.As<Quad, Lanes>(ref written);
                    var copy = written;

                    var tagged = new Tagged { Tag = "tag", Value = input + 5 };
                    var labeled = Unsafe.As<Tagged, Labeled>(ref tagged);

                    return unchecked(Hash(scaled) * 31 + Hash(copy) + (int)(lanes.Low.X + lanes.High.Y) * 3 +
                        (int)back.High.X * 5 + labeled.Count * 7 + ((string)labeled.Label).Length);
                }
            }
            """,
    };
}
