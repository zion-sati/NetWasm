// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Tests.Correctness;

namespace NetWasm.Compiler.Tests;

// A value type a method builds in a local and returns through a view of its bytes as the return type (Unsafe.As, as
// Matrix4x4 and Matrix3x2 return the Impl they build) is built in the caller's return buffer, where every byte is written
// before it is read. A padded struct leaves its padding unwritten, so it is built in the frame, whose bytes start zeroed:
// the delegate call site alternates each builder with one returning all ones, so a builder that wrote only some of the
// buffer would hand back the ones. What the padding reads is not defined (desktop's optimizing JIT builds the padded
// struct in the caller's buffer and leaves those bytes as the buffer had them; its minimal JIT zeroes them), so the
// fixture reads only the written byte of that field; ReturnBufferLocalFinderTests pins that NetWasm keeps it in the frame. A builder that throws between its stores leaves the caller's destination (a local, a
// static or an array element) as it was.
public sealed class ReturnBufferViewTests(CorrectnessTestRunner runner)
{
    internal const string Source = """
        using System;
        using System.Numerics;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;

        namespace ReturnBufferViewFixture;

        // Five fields, one more than a value type may return in results, so each returns through a buffer.
        public struct Impl { public long A; public long B; public long C; public long D; public long E; }
        public struct Wide { public long X; public long Y; public long Z; public long W; public long V; }
        public struct Padded { public byte B; public long L; public long M; public long N; public long O; }

        [StructLayout(LayoutKind.Explicit)]
        public struct Union
        {
            [FieldOffset(0)] public int I;
            [FieldOffset(0)] public long L;
            [FieldOffset(8)] public long H;
            [FieldOffset(16)] public long P;
            [FieldOffset(24)] public long Q;
            [FieldOffset(32)] public long R;
        }

        public struct GenericPair<T> where T : unmanaged { public T A; public T B; public T C; public T D; public T E; }
        public struct GenericView<T> where T : unmanaged { public T X; public T Y; public T Z; public T W; public T V; }

        public static class Builders<T> where T : unmanaged
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static GenericView<T> Make(T a, T b)
            {
                GenericPair<T> pair;
                pair.A = a;
                pair.B = b;
                pair.C = a;
                pair.D = b;
                pair.E = a;
                return Unsafe.As<GenericPair<T>, GenericView<T>>(ref pair);
            }
        }

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Wide Build(long a, long b)
            {
                Impl impl;
                impl.A = a;
                impl.B = b;
                impl.C = a + 1;
                impl.D = b + 1;
                impl.E = a ^ b;
                return Unsafe.As<Impl, Wide>(ref impl);
            }

            // A load of a field written before it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Wide BuildFromItself(long a, long b)
            {
                Impl impl;
                impl.A = a;
                impl.B = impl.A + b;
                impl.C = impl.B * 3;
                impl.D = impl.C - impl.A;
                impl.E = impl.D ^ b;
                return Unsafe.As<Impl, Wide>(ref impl);
            }

            // Bytes 1-7 are padding no store writes.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Wide BuildPadded(long a, long b)
            {
                Padded padded;
                padded.B = (byte)a;
                padded.L = b;
                padded.M = a + b;
                padded.N = a - b;
                padded.O = a * b;
                return Unsafe.As<Padded, Wide>(ref padded);
            }

            // The int overwrites the low half of the long under it.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Wide BuildUnion(long a, long b)
            {
                Union union;
                union.L = b << 33 | b;
                union.I = (int)a;
                union.H = a ^ b;
                union.P = a;
                union.Q = b;
                union.R = a + b;
                return Unsafe.As<Union, Wide>(ref union);
            }

            // Only the low byte of X is written: the rest of it is the padding.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Wide BuildPaddedWrittenBytes(long a, long b)
            {
                var wide = BuildPadded(a, b);
                wide.X &= 0xFF;
                return wide;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Wide AllOnes(long a, long b) => new() { X = -1, Y = -1, Z = -1, W = -1, V = -1 };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Check(long value)
            {
                if (value < 0) throw new InvalidOperationException();
            }

            // A call that can throw between the stores: when it throws, whatever the caller assigns the result to keeps
            // its old value, as the callee never returned.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Wide BuildChecked(long a, long b)
            {
                Impl impl;
                impl.A = a;
                Check(b);
                impl.B = b;
                impl.C = a;
                impl.D = b;
                impl.E = a;
                return Unsafe.As<Impl, Wide>(ref impl);
            }

            private static Wide s_kept = new() { X = 21, Y = 22, Z = 23, W = 24, V = 25 };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Matrix4x4 Add(Matrix4x4 a, Matrix4x4 b) => a + b;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Matrix4x4 Multiply(Matrix4x4 a, Matrix4x4 b) => a * b;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Matrix4x4 Negate(Matrix4x4 a) => -a;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Matrix4x4 Transpose(Matrix4x4 a) => Matrix4x4.Transpose(a);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Matrix4x4 Lerp(Matrix4x4 a, Matrix4x4 b) => Matrix4x4.Lerp(a, b, 0.5f);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Matrix4x4 Scale(float scale) => Matrix4x4.CreateScale(scale);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Matrix3x2 Add(Matrix3x2 a, Matrix3x2 b) => a + b;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Matrix3x2 Multiply(Matrix3x2 a, Matrix3x2 b) => a * b;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Matrix3x2 Negate(Matrix3x2 a) => -a;

            private static long Mix(long digest, long value) => unchecked(digest * 1000003 ^ value);

            private static long Bits(Matrix4x4 m)
            {
                long digest = 17;
                for (var row = 0; row < 4; row++)
                    for (var column = 0; column < 4; column++) digest = Mix(digest, BitConverter.SingleToInt32Bits(m[row, column]));
                return digest;
            }

            private static long Bits(Matrix3x2 m) => Mix(Mix(Mix(Mix(Mix(Mix(19, BitConverter.SingleToInt32Bits(m.M11)),
                BitConverter.SingleToInt32Bits(m.M12)), BitConverter.SingleToInt32Bits(m.M21)), BitConverter.SingleToInt32Bits(m.M22)),
                BitConverter.SingleToInt32Bits(m.M31)), BitConverter.SingleToInt32Bits(m.M32));

            private static long Bits(Wide wide) => Mix(Mix(Mix(Mix(wide.X, wide.Y), wide.Z), wide.W), wide.V);

            // Small whole numbers and halves, so every product and sum is exact and a fused multiply-add rounds as an
            // unfused one does.
            public static int Run(int input)
            {
                long digest = input;
                var m = Matrix4x4.CreateTranslation(1, 2, 3);
                var n = Matrix4x4.CreateScale(2);
                for (var round = 0; round < 4; round++)
                {
                    m = Add(m, n);
                    m = Multiply(m, Scale(0.5f));
                    m = Negate(m);
                    m = Transpose(m);
                    m = Lerp(m, n);
                    digest = Mix(digest, Bits(m));
                }
                var q = Matrix3x2.CreateTranslation(1, 2);
                var r = Matrix3x2.CreateScale(2);
                for (var round = 0; round < 4; round++)
                {
                    q = Add(q, r);
                    q = Multiply(q, r);
                    q = Negate(q);
                    digest = Mix(digest, Bits(q));
                }
                Func<long, long, Wide>[] builders = [AllOnes, Build, AllOnes, BuildFromItself, AllOnes, BuildPaddedWrittenBytes, AllOnes, BuildUnion];
                for (var round = 0; round < 3; round++)
                {
                    foreach (var builder in builders) digest = Mix(digest, Bits(builder(input + round, 7 - round)));
                }
                var kept = new Wide { X = 11, Y = 12, Z = 13, W = 14, V = 15 };
                var held = new Wide[] { new() { X = 31, Y = 32, Z = 33, W = 34, V = 35 } };
                for (var round = 0; round < 2; round++)
                {
                    var b = round == 0 ? -1 : 5;
                    try { kept = BuildChecked(input + 100, b); } catch (InvalidOperationException) { digest = Mix(digest, Bits(kept)); }
                    try { s_kept = BuildChecked(input + 200, b); } catch (InvalidOperationException) { digest = Mix(digest, Bits(s_kept)); }
                    try { held[0] = BuildChecked(input + 300, b); } catch (InvalidOperationException) { digest = Mix(digest, Bits(held[0])); }
                }
                digest = Mix(Mix(Mix(digest, Bits(kept)), Bits(s_kept)), Bits(held[0]));
                var ints = Builders<int>.Make(input, 3);
                var longs = Builders<long>.Make(input, -5);
                var doubles = Builders<double>.Make(input, 0.25);
                digest = Mix(Mix(Mix(Mix(Mix(Mix(digest, ints.X), ints.Y), longs.X), longs.Y), BitConverter.DoubleToInt64Bits(doubles.X)),
                    BitConverter.DoubleToInt64Bits(doubles.Y));
                digest = Mix(Mix(Mix(Mix(Mix(Mix(digest, ints.Z), ints.W), ints.V), longs.Z), longs.V),
                    BitConverter.DoubleToInt64Bits(doubles.W));
                return unchecked((int)(digest ^ digest >> 32));
            }
        }
        """;

    [Theory]
    [InlineData("Debug-Wasm32-Direct-Linked", FinalWasmOptimization.None)]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.None)]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.O1)]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.O3)]
    [InlineData("Release-Wasm32-Direct-Linked", FinalWasmOptimization.Oz)]
    [InlineData("Release-Wasm64-Direct-Linked", FinalWasmOptimization.O3)]
    public void AValueReturnedThroughAViewReadsAsOnDesktop(string cell, FinalWasmOptimization optimization) => runner.Run(
        new CorpusFixture("ReturnBufferViewFixture", "ReturnBufferViewFixture", Source, [41])
        {
            CaseId = "frame.return-buffer-view",
            RequiredRuntimeCapabilities = OracleRuntimeCapabilities.GarbageCollection,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
            ExposesLegacyTrace = false,
            OracleMode = OracleMode.SameSource,
            SameSourceReason = "Compare values returned through views of the bytes the callee built against the desktop runtime.",
            Optimization = optimization,
        });
}
