// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A struct in an object's field, a static field or behind a reference keeps the value it was read with when it is passed
// and a later argument changes where it lies: by a call, an inlined store, a store of the whole struct or of one field, a
// store to the local the reference points to, a view of other type, a class constructor that runs at a later static
// field, or a call that throws after its store. A null receiver throws before a later argument runs, a collection in a
// later argument leaves the value's references alive, and a callee that changes the field it was passed keeps its own
// value, whether it takes the struct by its fields or whole.
public sealed class StructReadInPlaceCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void APassedStructKeepsWhatItWasReadWith(FinalWasmOptimization optimization) =>
        runner.Run(new("StructReadInPlaceCorpus", "NetWasm.Correctness.StructReadInPlace", Source, [.. Enumerable.Range(0, 36)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
            using System;
            using System.Runtime.CompilerServices;
            using System.Runtime.InteropServices;

            namespace NetWasm.Correctness.StructReadInPlace;

            public struct Pair
            {
                public long A;
                public int B;
                public string? S;

                public Pair(long a, int b, string? s)
                {
                    A = a;
                    B = b;
                    S = s;
                }
            }

            public struct Words
            {
                public long A;
                public long B;
            }

            // More fields than a call passes one by one.
            public struct Wide
            {
                public long A, B, C, D, E;
            }

            public struct Outer
            {
                public int Before;
                public Pair I;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public long PassOwn(Pair other) => EntryPoint.Take(I, (I = other).A);

                [MethodImpl(MethodImplOptions.NoInlining)]
                public long PassOwnField() => EntryPoint.Take(I, I.A = 41);
            }

            public class Box
            {
                public int Before;
                public Pair F;
                public Wide W;
                public Words V;

                public Box(int a)
                {
                    F = new Pair(a, a + 1, "f" + a);
                    W.A = a;
                    W.E = a + 5;
                    V.A = a;
                    V.B = a + 2;
                }

                public virtual long Take(Pair first, long second) => EntryPoint.Mix(first) + second;
            }

            public sealed class OtherBox(int a) : Box(a)
            {
                public override long Take(Pair first, long second) => EntryPoint.Mix(first) * 3 + second;
            }

            public static class ChangesTheField
            {
                public static readonly long Value;

                static ChangesTheField()
                {
                    EntryPoint.Shared.F = new Pair(900, 901, "constructor");
                    Value = 7;
                }
            }

            public static class ChangesTheFieldToo
            {
                public static Pair Value;

                static ChangesTheFieldToo()
                {
                    EntryPoint.Shared.F = new Pair(800, 801, "too");
                    Value = new Pair(6, 5, "value");
                }
            }

            public static class EntryPoint
            {
                public static Pair Kept;
                public static Box Shared = new(0);
                private static int _notes;

                public static int Trace() => 0;

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static long Mix(Pair p) => p.A * 31 + p.B * 7 + (p.S is null ? 3 : p.S.Length * 100 + p.S[0]);

                [MethodImpl(MethodImplOptions.NoInlining)]
                public static long Take(Pair first, long second) => Mix(first) * 1000 + second;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long Take2(Pair first, Pair second) => Mix(first) * 1000 + Mix(second);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long TakeWords(Words first, long second) => first.A * 1000 + first.B * 100 + second;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long TakeWide(Wide first, long second) => first.A * 1000 + first.E * 100 + second;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long SetField(Box o)
                {
                    o.F = new Pair(60, 61, "set");
                    return 8;
                }

                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                private static long SetInline(Box o)
                {
                    o.F.A = 70;
                    o.F.S = null;
                    return 9;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long SetStatic()
                {
                    Kept = new Pair(50, 51, "static");
                    return 4;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long SetThenThrow(Box o, int when)
                {
                    o.F.A += 1000;
                    if (when % 2 == 0) throw new InvalidOperationException();
                    return when;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long Note() => ++_notes;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Box Make(int a) => new(a);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long Churn()
                {
                    Box? last = null;
                    for (var i = 0; i < 2000; i++) last = new Box(i);
                    return last!.F.A;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long ThroughReference(ref Pair r, Box o, bool own) =>
                    own ? Take(r, r.A = 33) : Take(r, o.F.A = 34);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long ChangesItsSource(Pair p, Box o)
                {
                    o.F.A = 5000;
                    p.B++;
                    o.F.B = 6000;
                    return Mix(p);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long ChangesItsWideSource(Wide p, Box o)
                {
                    o.W.A = 5000;
                    p.E++;
                    return p.A * 10 + p.E;
                }

                // On its own: a method with a filter reads no struct in place.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static long Filtered(Box o)
                {
                    var result = 0L;
                    try
                    {
                        result = Take(o.F, SetThenThrow(o, 4));
                    }
                    catch (InvalidOperationException) when (Take(o.F, o.F.A = 2) > 0)
                    {
                        result += Mix(o.F);
                    }
                    return result;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Pair Inner(ref Outer o) => o.I;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Pair Echo(Pair p) => p;

                private static Pair Of(int a) => new(a * 10 + 1, a * 10 + 2, "of" + a);

                public static int Run(int input)
                {
                    var result = Compute(input);
                    return (int)(result ^ result >> 32);
                }

                private static long Compute(int input)
                {
                    var o = new Box(input + 1);
                    var p = new Box(input + 20);
                    var x = new Outer { Before = 3, I = Of(input) };
                    var y = new Outer { Before = 4, I = Of(input + 7) };
                    switch (input)
                    {
                        case 0: return Take(o.F, 5);
                        case 1: return Take(o.F, SetField(o)) + Mix(o.F);
                        case 2: return Take(o.F, SetInline(o)) + Mix(o.F);
                        case 3: return Take(o.F, (o.F = p.F).A) + Mix(o.F);
                        case 4: return Take(o.F, o.F.A = 77) + Mix(o.F);
                        case 5:
                            Kept = Of(2);
                            return Take(Kept, SetStatic()) + Mix(Kept);
                        case 6:
                            Kept = Of(3);
                            return Take(Kept, Kept.A = 5) + Mix(Kept);
                        case 7:
                            Kept = Of(4);
                            return Take(Kept, (Kept = o.F).A) + Mix(Kept);
                        case 8: return ThroughReference(ref o.F, o, own: true) + Mix(o.F);
                        case 9: return ThroughReference(ref o.F, o, own: false) + Mix(o.F);
                        case 10:
                        {
                            ref var r = ref x.I;
                            return Take(r, x.I.A = 9) + Mix(x.I);
                        }
                        case 11:
                        {
                            var one = Of(1);
                            var two = Of(2);
                            ref var r = ref one;
                            return Take(r, (one = two).A) + Mix(one);
                        }
                        case 12:
                        {
                            ref var r = ref x;
                            return Take(r.I, (x.I = y.I).A) + Mix(x.I);
                        }
                        case 13:
                        {
                            ref var r = ref x;
                            return Take(r.I, (x = y).I.A) + Mix(x.I);
                        }
                        case 14:
                        {
                            var result = 0L;
                            try
                            {
                                result = Take(o.F, SetThenThrow(o, 2));
                            }
                            catch (InvalidOperationException)
                            {
                                result += 11;
                            }
                            return result + Mix(o.F);
                        }
                        case 15:
                        {
                            Box? none = p.Before == 0 ? null : p;
                            var before = _notes;
                            try
                            {
                                return Take(none!.F, Note());
                            }
                            catch (NullReferenceException)
                            {
                                return 100 + _notes - before;
                            }
                        }
                        case 16:
                            Shared = new Box(16);
                            return Take(Shared.F, ChangesTheField.Value) + Mix(Shared.F);
                        case 17:
                            Shared = new Box(17);
                            return Take2(Shared.F, ChangesTheFieldToo.Value) + Mix(Shared.F);
                        case 18: return Take(Make(18).F, Churn());
                        case 19: return TakeWords(o.V, Unsafe.As<Words, long>(ref o.V) = 5) + o.V.A;
                        case 20: return TakeWords(o.V, Unsafe.Add(ref Unsafe.As<Words, long>(ref o.V), 1) = 6) + o.V.B;
                        case 21:
                        {
                            var view = MemoryMarshal.CreateSpan(ref o.F, 1);
                            return Take(o.F, view[0].A = 12) + Mix(o.F);
                        }
                        case 22: return Take2(o.F, p.F) + Take2(o.F, o.F);
                        case 23:
                            (o.F, p.F) = (p.F, o.F);
                            return Take2(o.F, p.F);
                        case 24:
                        {
                            var sum = 0L;
                            for (var i = 0; i < 6; i++)
                            {
                                try
                                {
                                    sum += Take(o.F, SetThenThrow(o, i));
                                }
                                catch (InvalidOperationException)
                                {
                                    sum += o.F.A;
                                }
                                finally
                                {
                                    sum += Take(o.F, i);
                                }
                            }
                            return sum;
                        }
                        case 25:
                        {
                            Box other = input > 100 ? p : new OtherBox(input);
                            return other.Take(o.F, o.F.A = 3) + p.Take(o.F, SetField(o)) + Mix(o.F);
                        }
                        case 26:
                            x.I = Inner(ref x);
                            o.F = Echo(o.F);
                            return Take2(x.I, o.F);
                        case 27: return ChangesItsSource(o.F, o) + Mix(o.F);
                        case 28: return ChangesItsWideSource(o.W, o) + o.W.A;
                        case 29: return TakeWide(o.W, o.W.A = 5) + o.W.A;
                        case 30: return x.PassOwn(y.I) + Mix(x.I) + y.PassOwnField() + Mix(y.I);
                        case 31:
                        {
                            Func<Pair, long, long> take = Take;
                            return take(o.F, o.F.A = 3) + take(o.F, SetField(o));
                        }
                        case 32:
                        {
                            ref var r = ref o.F;
                            Pair kept;
                            long s;
                            (kept, s) = (r, SetField(o));
                            return Take2(kept, r) + s;
                        }
                        case 33:
                            Kept = Of(5);
                            (Kept, o.F) = (o.F, Kept);
                            return Take2(Kept, o.F);
                        case 34: return Filtered(o);
                        default: return Take(Make(input).F, Take(o.F, Take(p.F, o.F.A = 1)));
                    }
                }
            }
            """;
}
