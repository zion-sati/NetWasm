// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Unboxing to a value type, run against desktop .NET over every kind of object: null, a boxed T, T's underlying
// primitive or an enum of it, another enum, an enum of another assembly, a wider or narrower integer, a string and boxed structs. unbox.any
// Nullable<T> takes a null object as no value and otherwise only a boxed T exactly, where unbox.any T also takes an
// enum for its underlying type and that type for the enum. The speed and size levels build a Nullable<T> a local holds
// field by field, and a struct unboxed into a local that splits is read field by field out of its box
// (NullableUnboxCompilationTests checks the frames). The
// unboxes sit beside values already on the stack, inside a try, in a loop, twice in one method, inlined into their
// caller, in generic code and in a local whose address escapes, beside one that does not; a struct's value holds a
// string while it allocates. Other values go straight to a return, a field, an array element, a box, and an argument
// of a static, a virtual and a generic method.
public sealed class NullableUnboxCorpusTests(CorrectnessTestRunner runner)
{
    // Two inputs for each of the 33 cases Run dispatches.
    private const int Inputs = 66;

    public static TheoryData<FinalWasmOptimization> Levels =>
    [
        FinalWasmOptimization.O0, FinalWasmOptimization.O1, FinalWasmOptimization.Os, FinalWasmOptimization.Oz,
        FinalWasmOptimization.O3,
    ];

    [Theory]
    [MemberData(nameof(Levels))]
    public void EachUnboxMatchesDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("NullableUnbox" + optimization, "NullableUnboxFixture", Source, [.. Enumerable.Range(0, Inputs)])
        {
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Numerics;
        using System.Runtime.CompilerServices;

        namespace NullableUnboxFixture;

        public enum Mode { A, B, C }
        public enum Other { X, Y }
        public enum Narrow : short { P = 4 }

        public struct Pair
        {
            public int A;
            public int B;
        }

        public struct Named
        {
            public string Text;
            public int Count;
        }

        public struct Wide
        {
            public int A, B, C, D, E, F, G, H, I;
        }

        public sealed class Holder
        {
            public int? Value;
        }

        public abstract class Taker
        {
            public abstract int Take(int? n);
        }

        public sealed class Doubler : Taker
        {
            public override int Take(int? n) => n.HasValue ? n.Value * 2 : -100;
        }

        public sealed class Halver : Taker
        {
            public override int Take(int? n) => n.HasValue ? n.Value / 2 : -300;
        }

        public static class EntryPoint
        {
            // The objects an unbox meets, by number: null, boxed integers of every width and sign, enums of int and of
            // other widths, a double, a string, a vector and structs.
            private static object Pick(int input, int which) => which switch
            {
                0 => null,
                1 => 5 + input,
                2 => Mode.B,
                3 => Other.Y,
                4 => (long)(7 + input),
                5 => (uint)(9 + input),
                6 => (short)(11 + input),
                7 => Narrow.P,
                8 => 2.5 + input,
                9 => "text",
                10 => new Pair { A = input, B = 2 },
                11 => new Named { Text = new string('n', input + 1), Count = input },
                12 => new Wide { A = 1, I = input },
                13 => new Vector4(input, 2, 3, 4),
                14 => DayOfWeek.Friday,
                _ => (byte)1,
            };

            private const int Objects = 16;

            // Each object's outcome folded into one number: the case's value, or which exception it threw.
            private static int Fold(int input, Func<object, int> unbox)
            {
                var hash = 17;
                for (var which = 0; which < Objects; which++)
                {
                    int code;
                    try
                    {
                        code = unbox(Pick(input, which));
                    }
                    catch (InvalidCastException)
                    {
                        code = -1000;
                    }
                    catch (NullReferenceException)
                    {
                        code = -2000;
                    }
                    hash = unchecked(hash * 31 + code);
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxInt(object o) { var n = (int?)o; return n.HasValue ? n.Value + 1 : -100; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxEnum(object o) { var n = (Mode?)o; return n.HasValue ? (int)n.Value + 10 : -100; }
            // An enum of another assembly.
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxDay(object o) { var n = (DayOfWeek?)o; return n.HasValue ? (int)n.Value + 20 : -100; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxLong(object o) => (int)(((long?)o) ?? -3L);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxCoalesce(object o) => (int)((((double?)o) ?? 1.25) * 4);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxPair(object o) { var n = (Pair?)o; return n.HasValue ? n.Value.A * 10 + n.Value.B : -100; }
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int UnboxNamed(object o)
            {
                var n = (Named?)o;
                // An allocation while the value's string is held, which a collection may move.
                var other = new string('x', 3);
                return n.HasValue ? n.Value.Text.Length * 10 + n.Value.Count + other.Length : -100;
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxWide(object o) { var n = (Wide?)o; return n.HasValue ? n.Value.A + n.Value.I : -100; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxVector(object o) { var n = (Vector4?)o; return n.HasValue ? (int)(n.Value.X + n.Value.Y) : -100; }
            [MethodImpl(MethodImplOptions.NoInlining)] private static int Sum(int a, int? b) => a + (b ?? 50);
            [MethodImpl(MethodImplOptions.NoInlining)] private static int SumPair(Pair a, int? b) => a.A + a.B * 3 + (b ?? 60);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxBelow(object o) => Sum(7, (int?)o);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxPairBelow(object o) => SumPair(new Pair { A = 1, B = 2 }, (int?)o);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxTwoSites(object o) => (((int?)o) ?? 1) * 100 + (int)(((Mode?)o) ?? Mode.C);
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int UnboxLoop(object o)
            {
                var total = 0;
                for (var i = 0; i < 3; i++) total += ((int?)o ?? i) + i;
                return total;
            }
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int UnboxCaught(object o)
            {
                try
                {
                    var n = (int?)o;
                    return n.GetValueOrDefault() + 1;
                }
                catch (InvalidCastException)
                {
                    return -50;
                }
            }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxGeneric<T>(object o) where T : struct { var n = (T?)o; return n.HasValue ? 1 : 0; }
            [MethodImpl(MethodImplOptions.NoInlining)] private static void Touch(ref int? n) => n = n.HasValue ? n.Value * 2 : 9;
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxEscaped(object o) { var n = (int?)o; Touch(ref n); return n.GetValueOrDefault(); }
            [MethodImpl(MethodImplOptions.AggressiveInlining)] private static int InlinedUnbox(object o) => ((int?)o) ?? 4;
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxPlainInt(object o) => (int)o + 1;
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxPlainEnum(object o) => (int)(Mode)o + 2;
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxPlainDouble(object o) => (int)((double)o * 2);
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxPlainVector(object o) => (int)((Vector4)o).Y;
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxPlainPair(object o) => ((Pair)o).B;
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxPlainLocal(object o) { var p = (Pair)o; return p.A * 10 + p.B; }
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int UnboxPlainNamed(object o)
            {
                var p = (Named)o;
                // An allocation while the string read out of the box is held, which a collection may move.
                var other = new string('x', 3);
                return p.Text.Length * 10 + p.Count + other.Length;
            }
            // No field of the value is read: the unbox still throws for null and for any other type.
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxPlainUnread(object o) { var p = (Pair)o; p.A = 4; return 7; }
            [MethodImpl(MethodImplOptions.NoInlining)] public static int? UnboxReturned(object o) => (int?)o;
            [MethodImpl(MethodImplOptions.NoInlining)] public static void UnboxField(Holder h, object o) => h.Value = (int?)o;
            [MethodImpl(MethodImplOptions.NoInlining)] public static void UnboxElement(int?[] a, object o) => a[1] = (int?)o;
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxBoxed(object o) { object b = (int?)o; return b is int i ? i + 3 : -100; }
            [MethodImpl(MethodImplOptions.NoInlining)] private static int Take(int? n) => n ?? -100;
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxArgument(object o) => Take((int?)o) + 1;
            private static readonly Taker[] Takers = [new Doubler(), new Halver()];
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxVirtual(object o, int which) => Takers[which].Take((int?)o);
            [MethodImpl(MethodImplOptions.NoInlining)] private static int TakeAny<T>(T n) => n is null ? -100 : n.GetHashCode() + 5;
            [MethodImpl(MethodImplOptions.NoInlining)] public static int UnboxGenericArgument(object o) => TakeAny((int?)o);
            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int UnboxMixed(object o)
            {
                var escaped = (int?)o;
                Touch(ref escaped);
                var kept = (int?)o;
                return escaped.GetValueOrDefault() * 10 + kept.GetValueOrDefault();
            }

            public static int Int(int input) => Fold(input, UnboxInt);
            public static int Enum(int input) => Fold(input, UnboxEnum);
            public static int Day(int input) => Fold(input, UnboxDay);
            public static int Long(int input) => Fold(input, UnboxLong);
            public static int Coalesce(int input) => Fold(input, UnboxCoalesce);
            public static int Struct(int input) => Fold(input, UnboxPair);
            public static int Reference(int input) => Fold(input, UnboxNamed);
            public static int Large(int input) => Fold(input, UnboxWide);
            public static int Lanes(int input) => Fold(input, UnboxVector);
            public static int Below(int input) => Fold(input, UnboxBelow);
            public static int PairBelow(int input) => Fold(input, UnboxPairBelow);
            public static int TwoSites(int input) => Fold(input, UnboxTwoSites);
            public static int Loop(int input) => Fold(input, UnboxLoop);
            public static int Caught(int input) => Fold(input, UnboxCaught);
            public static int Generic(int input) => unchecked(Fold(input, UnboxGeneric<int>) * 7 + Fold(input, UnboxGeneric<Mode>));
            public static int Escaped(int input) => Fold(input, UnboxEscaped);
            public static int Inlined(int input)
            {
                var total = 0;
                for (var which = 0; which < 3; which++) total = total * 10 + InlinedUnbox(Pick(input, which == 2 ? 0 : 1));
                return total;
            }
            public static int PlainInt(int input) => Fold(input, UnboxPlainInt);
            public static int PlainEnum(int input) => Fold(input, UnboxPlainEnum);
            public static int PlainDouble(int input) => Fold(input, UnboxPlainDouble);
            public static int PlainVector(int input) => Fold(input, UnboxPlainVector);
            public static int PlainPair(int input) => Fold(input, UnboxPlainPair);
            public static int Returned(int input) => Fold(input, o => UnboxReturned(o) ?? -100);
            public static int Field(int input) => Fold(input, o => { var h = new Holder(); UnboxField(h, o); return h.Value ?? -100; });
            public static int Element(int input) => Fold(input, o => { var a = new int?[2]; UnboxElement(a, o); return a[1] ?? -100; });
            public static int Boxed(int input) => Fold(input, UnboxBoxed);
            public static int Argument(int input) => Fold(input, UnboxArgument);
            public static int Virtual(int input) => unchecked(Fold(input, o => UnboxVirtual(o, 0)) * 3 + Fold(input, o => UnboxVirtual(o, 1)));
            public static int GenericArgument(int input) => Fold(input, UnboxGenericArgument);
            public static int Mixed(int input) => Fold(input, UnboxMixed);
            public static int PlainLocal(int input) => Fold(input, UnboxPlainLocal);
            public static int PlainNamed(int input) => Fold(input, UnboxPlainNamed);
            public static int PlainUnread(int input) => Fold(input, UnboxPlainUnread);

            public static int Trace() => 0;

            // Case input / 2 of the list, with input % 2 * 3 as its input.
            public static int Run(int input) => (input / 2) switch
            {
                0 => Int(input % 2 * 3), 1 => Enum(input % 2 * 3), 2 => Long(input % 2 * 3), 3 => Coalesce(input % 2 * 3),
                4 => Struct(input % 2 * 3), 5 => Reference(input % 2 * 3), 6 => Large(input % 2 * 3), 7 => Lanes(input % 2 * 3),
                8 => Below(input % 2 * 3), 9 => PairBelow(input % 2 * 3), 10 => TwoSites(input % 2 * 3), 11 => Loop(input % 2 * 3),
                12 => Caught(input % 2 * 3), 13 => Generic(input % 2 * 3), 14 => Escaped(input % 2 * 3),
                15 => Inlined(input % 2 * 3), 16 => PlainInt(input % 2 * 3), 17 => PlainEnum(input % 2 * 3),
                18 => PlainDouble(input % 2 * 3), 19 => PlainVector(input % 2 * 3), 20 => PlainPair(input % 2 * 3),
                21 => Returned(input % 2 * 3), 22 => Field(input % 2 * 3), 23 => Element(input % 2 * 3),
                24 => Boxed(input % 2 * 3), 25 => Argument(input % 2 * 3), 26 => Virtual(input % 2 * 3),
                27 => GenericArgument(input % 2 * 3), 28 => Mixed(input % 2 * 3), 29 => PlainLocal(input % 2 * 3),
                30 => PlainNamed(input % 2 * 3), 31 => Day(input % 2 * 3), _ => PlainUnread(input % 2 * 3),
            };

            // Every case in one program, for its code.
            public static int All(int input) => unchecked(Int(input) + Enum(input) + Long(input) + Coalesce(input) +
                Struct(input) + Reference(input) + Large(input) + Lanes(input) + Below(input) + PairBelow(input) +
                TwoSites(input) + Loop(input) + Caught(input) + Generic(input) + Escaped(input) + Inlined(input) +
                PlainInt(input) + PlainEnum(input) + PlainDouble(input) + PlainVector(input) + PlainPair(input) +
                Returned(input) + Field(input) + Element(input) + Boxed(input) + Argument(input) + Virtual(input) +
                GenericArgument(input) + Mixed(input) + PlainLocal(input) + PlainNamed(input) + PlainUnread(input) + Day(input));
        }
        """;
}
