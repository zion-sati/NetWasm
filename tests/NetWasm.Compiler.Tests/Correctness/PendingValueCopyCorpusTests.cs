// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A struct local or argument read as a value keeps the value it was read with when a later argument's call writes it
// through an address taken before the read (a ref local, a ref struct holding the ref, a constructor taking it),
// whether the value goes to an inlined call's parameter, a tuple, a deconstruction into a local or a parameter, a call
// that takes it whole or by its lanes, also an argument a call takes from its parameter, and a temporary built field by
// field and passed whole that an inlined callee writes after its load or before it. A value also waits while an inlined
// callee writes, clears or views another local through its address (it keeps its value), or the value's own local (it
// keeps the value read before the write), including a local cleared and filled through its address whose lanes may be
// promoted, Matrix4x4.Lerp's own shape, and the same writes to a value's own local kept in the frame (by a call taking
// its address, or a declared size, as a local or an argument, waiting for a store or a call). A local rebuilt by a
// constructor that reads the local's old value through an address (its own, one held in a ref local, a span or a pointer,
// or one of its fields') gives the constructor the whole old value: each case's result is desktop's, in Debug CIL (which leaves the value on the stack across the call) as in Release.
public sealed class PendingValueCopyCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AValueKeepsWhatItWasReadWith(FinalWasmOptimization optimization) =>
        runner.Run(new("PendingValueCopyCorpus", "NetWasm.Correctness.PendingValueCopy", Source, [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 21, 22, 23, 24, 25, 26, 27, 28, 29, 30, 31, 32, 33, 34, 35, 36, 37, 38, 39, 40, 41, 42, 43])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            AllowUnsafe = true,
        });

    private const string Source = """
            using System;
            using System.Numerics;
            using System.Runtime.CompilerServices;
            using System.Runtime.InteropServices;

            namespace NetWasm.Correctness.PendingValueCopy;

            public struct Big
            {
                public long A;
                public long B;
                public long C;
                public long D;
            }

            // A declared size keeps a struct whose whole value is read in the frame, unsplit.
            [StructLayout(LayoutKind.Sequential, Size = 48)]
            public struct Sized
            {
                public long A;
                public long B;
            }

            public struct Lanes
            {
                public float X;
                public float Y;
            }

            // Its constructors read the value they replace.
            public struct Rebuilt
            {
                public long A;
                public long B;
                public string Text;

                public Rebuilt(long a, long b)
                {
                    A = a;
                    B = b;
                    Text = "t" + a;
                }

                public Rebuilt(ref Rebuilt old)
                {
                    A = old.B;
                    B = old.A + old.B;
                    Text = old.Text + "r";
                }

                public Rebuilt(in Rebuilt old, long more)
                {
                    A = old.B + more;
                    B = old.A;
                    Text = old.Text;
                }

                public Rebuilt(ref long part, long more)
                {
                    A = more;
                    B = part + 1;
                    Text = "p";
                }

                public Rebuilt(ReadOnlySpan<Rebuilt> old)
                {
                    A = old[0].B;
                    B = old[0].A;
                    Text = old[0].Text;
                }

                public readonly int Sum() => (int)(A * 1000 + B * 10) + (Text is null ? 5 : Text.Length);
            }

            // Its constructor reads the value it replaces by a pointer kept elsewhere.
            public unsafe struct Pointed
            {
                public static Pointed* Held;

                public long A;
                public long B;

                public Pointed(in long more)
                {
                    A = more;
                    B = Held->A + 1;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static void Hold(ref Pointed value) => Held = (Pointed*)Unsafe.AsPointer(ref value);
            }

            public ref struct Holder
            {
                public ref Big R;

                public Holder(ref Big r)
                {
                    R = ref r;
                }
            }

            public sealed class Bumper
            {
                public long Seen;

                public Bumper(ref Big b)
                {
                    b.A += 100;
                    Seen = b.A;
                }
            }

            public static class EntryPoint
            {
                public static int Trace() => 0;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long Bump(ref Big b)
                {
                    b.A += 100;
                    return b.A;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long BumpVia(Holder h)
                {
                    h.R.A += 100;
                    return h.R.A;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static float BumpLanes(ref Lanes l)
                {
                    l.X += 100;
                    return l.X;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static long Take(Big first, long second) => first.A * 10000 + second;

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static float Reset(ref Lanes l)
                {
                    l.X = 0;
                    return 1;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static float Set(ref Lanes l, float v)
                {
                    l.X = v;
                    return 2;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long TakeCalled(Big first, long second) => first.A * 10000 + second;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static float TakeLanes(Lanes first, float second) => first.X * 10000 + second;

                public static int Run(int input)
                {
                    var x = new Big { A = input + 1, D = 7 };
                    ref var r = ref x;
                    switch (input)
                    {
                        case 0:
                            return (int)Take(x, Bump(ref r));
                        case 1:
                        {
                            var h = new Holder(ref x);
                            return (int)Take(x, BumpVia(h));
                        }
                        case 2:
                        {
                            var t = (x, Bump(ref r));
                            return (int)(t.Item1.A * 10000 + t.Item2);
                        }
                        case 3:
                        {
                            Big y;
                            long s;
                            (y, s) = (x, Bump(ref r));
                            return (int)(y.A * 10000 + s);
                        }
                        case 4:
                            return (int)TakeCalled(x, Bump(ref r));
                        case 5:
                            return IntoParameter(x, default);
                        case 6:
                            return FromArgument(x);
                        case 7:
                        {
                            Big y;
                            Bumper b;
                            (y, b) = (x, new Bumper(ref r));
                            return (int)(y.A * 10000 + b.Seen);
                        }
                        case 8:
                        {
                            var l = new Lanes { X = input, Y = 3 };
                            ref var rl = ref l;
                            return (int)TakeLanes(l, BumpLanes(ref rl));
                        }
                        case 10:
                            return ForwardArgument(x);
                        case 11:
                            return ForwardLanes(new Lanes { X = input, Y = 3 });
                        case 12:
                            return InlineArgument(x);
                        case 13:
                            return ResetLanes(input);
                        case 14:
                            return SetLanes(input);
                        case 15:
                            return ResetBefore(input);
                        case 16:
                            return ResetBig(input);
                        case 17:
                            return WriteOther(input);
                        case 18:
                            return WriteSelf(input);
                        case 19:
                            return ClearOther(input);
                        case 20:
                            return ClearSelf(input);
                        case 21:
                            return FilledLanes(input);
                        case 22:
                            return ViewOther(input);
                        case 23:
                            return ViewSelf(input);
                        case 24:
                            return LerpMatrix(input);
                        case 25:
                            return WriteSelfFramed(input);
                        case 26:
                            return ClearSelfFramed(input);
                        case 27:
                            return SizedSelf(input);
                        case 28:
                            return SizedArgument(new Sized { A = input + 1 });
                        case 29:
                            return SizedCalled(input);
                        case 30:
                            return SizedSet(input);
                        case 31:
                            return SizedSetCalled(input);
                        case 32:
                            return ResetArgument(new Lanes { X = input + 1 });
                        case 33:
                            return SetArgument(new Lanes { X = input + 1 }, input + 50);
                        case 34:
                            return RebuildFromItself(input);
                        case 35:
                            return RebuildFromReadOnly(input);
                        case 36:
                            return RebuildFromHeldAddress(input);
                        case 37:
                            return RebuildFromField(input);
                        case 38:
                            return RebuildInLoop(input);
                        case 39:
                            return RebuildFromValues(input);
                        case 40:
                            return RebuildFromSpan(input);
                        case 41:
                            return RebuildFromPointer(input);
                        case 42:
                            return RebuildFromPointerTakenInCall(input);
                        case 43:
                            return RebuildAfterCall(input);
                        default:
                        {
                            var l = new Lanes { X = input, Y = 3 };
                            ref var rl = ref l;
                            Lanes m;
                            float s;
                            (m, s) = (l, BumpLanes(ref rl));
                            return (int)(m.X * 10000 + s);
                        }
                    }
                }

                // The value goes to a parameter.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int IntoParameter(Big x, Big p)
                {
                    ref var r = ref x;
                    long s;
                    (p, s) = (x, Bump(ref r));
                    return (int)(p.A * 10000 + s);
                }

                // An argument a call may take from its parameter.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ForwardArgument(Big a)
                {
                    ref var r = ref a;
                    return (int)TakeCalled(a, Bump(ref r));
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ForwardLanes(Lanes l)
                {
                    ref var r = ref l;
                    return (int)TakeLanes(l, BumpLanes(ref r));
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int InlineArgument(Big a)
                {
                    ref var r = ref a;
                    return (int)Take(a, Bump(ref r));
                }

                // A temporary built field by field and passed whole, written by an inlined callee after its load.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ResetLanes(int input)
                {
                    float f = input + 1;
                    Lanes t = default;
                    t.X = f;
                    return (int)TakeLanes(t, Reset(ref t));
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int SetLanes(int input)
                {
                    float f = input + 1;
                    float g = input + 50;
                    Lanes t = default;
                    t.X = f;
                    return (int)TakeLanes(t, Set(ref t, g));
                }

                // An argument passed whole, written through its own address by an inlined callee after its load.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ResetArgument(Lanes a) => (int)TakeLanes(a, Reset(ref a));

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int SetArgument(Lanes a, float g) => (int)TakeLanes(a, Set(ref a, g));

                // Written before its load, which must see the write.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ResetBefore(int input)
                {
                    float f = input + 1;
                    Lanes t = default;
                    t.X = f;
                    var k = Reset(ref t);
                    return (int)TakeLanes(t, k);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ResetBig(int input)
                {
                    Big t = default;
                    t.A = input + 1;
                    ref var r = ref t;
                    return (int)Take(t, Bump(ref r));
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static long Fill(ref Big b, long v)
                {
                    b.A = v;
                    b.B = v + 1;
                    return 2;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static long Clear(ref Big b)
                {
                    b = default;
                    return 3;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static long ViewWrite(ref Big b, long v)
                {
                    Unsafe.As<Big, long>(ref b) = v;
                    return 4;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static float Mix(ref Lanes l, int v)
                {
                    l.X = v;
                    l.Y = v + 2;
                    return Noise(v);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static float Noise(int v) => v * 3;

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static long FillSized(ref Sized b, long v)
                {
                    b.A = v;
                    b.B = v + 1;
                    return 2;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static long SetSized(ref Sized b, long v)
                {
                    b.A = v;
                    return 5;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long TakeSized(Sized first, long second) => first.A * 10000 + second;

                // The value's own local, kept in the frame by a call that takes its address, written through that
                // address by an inlined callee while the value waits for its store.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int WriteSelfFramed(int input)
                {
                    Big t = default;
                    t.A = input + 1;
                    Bump(ref t);
                    Big y;
                    long s;
                    (y, s) = (t, Fill(ref t, input + 40));
                    return (int)(y.A * 10000 + s * 100 + t.A);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ClearSelfFramed(int input)
                {
                    Big t = default;
                    t.A = input + 1;
                    Bump(ref t);
                    Big y;
                    long s;
                    (y, s) = (t, Clear(ref t));
                    return (int)(y.A * 10000 + s * 100 + t.A);
                }

                // A struct of declared size, whose address never escapes, written through its own address while its
                // value waits for a store, as a local and as an argument, and for a call.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int SizedSelf(int input)
                {
                    Sized t = default;
                    t.A = input + 1;
                    Sized y;
                    long s;
                    (y, s) = (t, FillSized(ref t, input + 40));
                    return (int)(y.A * 10000 + s * 100 + t.A);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int SizedArgument(Sized a)
                {
                    Sized y;
                    long s;
                    (y, s) = (a, FillSized(ref a, a.A + 40));
                    return (int)(y.A * 10000 + s * 100 + a.A);
                }

                // A single write, which the inlined body makes through the local's own address.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int SizedSet(int input)
                {
                    Sized t = default;
                    t.A = input + 1;
                    Sized y;
                    long s;
                    (y, s) = (t, SetSized(ref t, input + 40));
                    return (int)(y.A * 10000 + s * 100 + t.A);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int SizedSetCalled(int input)
                {
                    Sized t = default;
                    t.A = input + 1;
                    return (int)(TakeSized(t, SetSized(ref t, input + 40)) + t.A);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int SizedCalled(int input)
                {
                    Sized t = default;
                    t.A = input + 1;
                    return (int)(TakeSized(t, FillSized(ref t, input + 40)) + t.A);
                }

                // Another local written through its address while the value waits.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int WriteOther(int input)
                {
                    Big t = default;
                    t.A = input + 1;
                    Big u = default;
                    Big y;
                    long s;
                    (y, s) = (t, Fill(ref u, input + 40));
                    return (int)(y.A * 10000 + s * 100 + u.A);
                }

                // The value's own local written through its address while the value waits.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int WriteSelf(int input)
                {
                    Big t = default;
                    t.A = input + 1;
                    Big y;
                    long s;
                    (y, s) = (t, Fill(ref t, input + 40));
                    return (int)(y.A * 10000 + s * 100 + t.A);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ClearOther(int input)
                {
                    Big t = default;
                    t.A = input + 1;
                    Big u = new Big { A = 9 };
                    Big y;
                    long s;
                    (y, s) = (t, Clear(ref u));
                    return (int)(y.A * 10000 + s * 100 + u.A);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ClearSelf(int input)
                {
                    Big t = default;
                    t.A = input + 1;
                    Big y;
                    long s;
                    (y, s) = (t, Clear(ref t));
                    return (int)(y.A * 10000 + s * 100 + t.A);
                }

                // A local cleared and filled through its address (its lanes may be promoted), read whole, and consumed
                // after another local's writes and a call.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int FilledLanes(int input)
                {
                    Lanes t = default;
                    t.X = input + 1;
                    t.Y = 3;
                    Lanes u = default;
                    Lanes y;
                    float s;
                    (y, s) = (t, Mix(ref u, input));
                    return (int)(y.X * 10000 + y.Y * 1000 + s + u.X);
                }

                // Another local written through an Unsafe.As view while the value waits.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ViewOther(int input)
                {
                    Big t = default;
                    t.A = input + 1;
                    Big u = default;
                    Big y;
                    long s;
                    (y, s) = (t, ViewWrite(ref u, input + 60));
                    return (int)(y.A * 10000 + s * 100 + u.A);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int ViewSelf(int input)
                {
                    Big t = default;
                    t.A = input + 1;
                    Big y;
                    long s;
                    (y, s) = (t, ViewWrite(ref t, input + 60));
                    return (int)(y.A * 10000 + s * 100 + t.A);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int RebuildFromItself(int input)
                {
                    var t = new Rebuilt(input, input + 3);
                    t = new Rebuilt(ref t);
                    return t.Sum();
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int RebuildFromReadOnly(int input)
                {
                    var t = new Rebuilt(input, input + 3);
                    t = new Rebuilt(in t, 2);
                    return t.Sum();
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int RebuildFromHeldAddress(int input)
                {
                    var t = new Rebuilt(input, input + 3);
                    ref var held = ref t;
                    t = new Rebuilt(ref held);
                    return t.Sum();
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int RebuildFromField(int input)
                {
                    var t = new Rebuilt(input, input + 3);
                    t = new Rebuilt(ref t.B, 4);
                    return t.Sum();
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int RebuildInLoop(int input)
                {
                    var t = new Rebuilt(1, 1);
                    for (var step = 0; step < input % 7 + 2; step++) t = new Rebuilt(ref t);
                    return t.Sum();
                }

                // Nothing here takes the local's address, so the value may be built in place.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int RebuildFromValues(int input)
                {
                    var t = new Rebuilt(input, input + 3);
                    t = new Rebuilt(t.B, t.A);
                    return (int)(t.A * 1000 + t.B * 10);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int RebuildFromSpan(int input)
                {
                    var t = new Rebuilt(input, input + 3);
                    var held = MemoryMarshal.CreateReadOnlySpan(ref t, 1);
                    t = new Rebuilt(held);
                    return t.Sum();
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static unsafe int RebuildFromPointer(int input)
                {
                    long more = input + 5;
                    var t = new Pointed { A = input };
                    Pointed.Held = &t;
                    t = new Pointed(in more);
                    return (int)(t.A * 1000 + t.B);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int RebuildFromPointerTakenInCall(int input)
                {
                    long more = input + 5;
                    var t = new Pointed { A = input };
                    Pointed.Hold(ref t);
                    t = new Pointed(in more);
                    return (int)(t.A * 1000 + t.B);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Grow(ref Rebuilt value) => value.A += 2;

                // Only a call takes the local's address, and is done with it, so the value may be built in place.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int RebuildAfterCall(int input)
                {
                    long part = input + 9;
                    var t = new Rebuilt(input, input + 3);
                    Grow(ref t);
                    var before = t.A;
                    t = new Rebuilt(ref part, before);
                    Grow(ref t);
                    return t.Sum();
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int LerpMatrix(int input)
                {
                    var a = Matrix4x4.CreateTranslation(input, 2, 3);
                    var b = Matrix4x4.CreateScale(input + 4);
                    var m = Matrix4x4.Lerp(a, b, 0.25f);
                    return (int)(m.M11 * 1000 + m.M41 * 100 + m.M44 * 10 + m.M22);
                }

                // The value is an argument's.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int FromArgument(Big a)
                {
                    ref var r = ref a;
                    Big y;
                    long s;
                    (y, s) = (a, Bump(ref r));
                    return (int)(y.A * 10000 + s);
                }
            }
            """;
}
