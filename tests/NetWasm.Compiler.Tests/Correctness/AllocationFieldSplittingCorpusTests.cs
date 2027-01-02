// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// An object that needs no allocation, with fields narrower than an int32 and fields that are structs: written, read, and
// used through their addresses, by accesses, a clear, methods called on them (inlined or not), a nested struct's fields
// and an enumerator's own methods. The object is made anew in loops, so each round starts from zeroed fields. Uses that
// keep a field's address past the object (a reference returned by the struct, a ref struct that takes it, a reference
// passed on), fields that overlap and a struct seen as another type keep the results desktop gives.
public sealed class AllocationFieldSplittingCorpusTests(CorrectnessTestRunner runner)
{
    // The source's cases, each run with all of its inputs.
    private static readonly ImmutableArray<int> Selectors = [.. Enumerable.Range(0, 16)];

    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void SplitFieldsHoldWhatTheObjectsWould(FinalWasmOptimization optimization) =>
        runner.Run(new("AllocationFieldSplitting", "NetWasm.Correctness.AllocationFieldSplitting", Source, Selectors)
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Diagnostics.CodeAnalysis;
        using System.Runtime.CompilerServices;
        using System.Runtime.InteropServices;
        using System.Runtime.Intrinsics;

        namespace NetWasm.Correctness.AllocationFieldSplitting;

        public enum Small : byte { A, B, C }

        public enum Signed : short { Low = -300, High = 300 }

        public sealed class Narrow
        {
            public byte U8;
            public sbyte I8;
            public ushort U16;
            public short I16;
            public char C;
            public bool Flag;
            public Small Small;
            public Signed Signed;

            public Narrow(byte u8, bool flag, char c)
            {
                U8 = u8;
                Flag = flag;
                C = c;
                I8 = -3;
            }
        }

        public struct Point
        {
            public int X;
            public long Y;

            public Point(int x, long y) { X = x; Y = y; }

            public int Bump(int by) => X += by;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public int BumpCalled(int by) => X += by * 3;

            public readonly long Sum() => X + Y;

            // Called, not inlined, so what it returns is all the caller sees.
            [UnscopedRef]
            [MethodImpl(MethodImplOptions.NoInlining)]
            public ref int Self() => ref X;

            public override readonly string ToString() => X + "/" + Y;
        }

        public struct Named
        {
            public string? Text;
            public int Count;
        }

        public struct Outer
        {
            public Point Inner;
            public Named Named;
            public byte Tag;
        }

        public ref struct Keeper
        {
            public ref int Kept;
        }

        public struct Capturing
        {
            public int Value;

            [UnscopedRef]
            [MethodImpl(MethodImplOptions.NoInlining)]
            public void Capture(out Keeper keeper) => keeper = new Keeper { Kept = ref Value };
        }

        [InlineArray(3)]
        public struct Three
        {
            private int _first;
        }

        [StructLayout(LayoutKind.Explicit)]
        public struct Overlaid
        {
            [FieldOffset(0)] public int Bits;
            [FieldOffset(0)] public float Number;
        }

        [StructLayout(LayoutKind.Explicit)]
        public sealed class Overlapping
        {
            [FieldOffset(0)] public int Bits;
            [FieldOffset(0)] public float Number;
        }

        public sealed class Holder
        {
            public Point Point;
            public Outer Outer;
            public Named Named;
            public readonly Point Fixed;

            public Holder() { }

            public Holder(Point fixedPoint) { Fixed = fixedPoint; }
        }

        public sealed class Values
        {
            public int? Maybe;
            public (int, long) Pair;
            public decimal Money;
            public Vector128<int> Lanes;
            public Overlaid Overlaid;
            public Three Three;
            public Capturing Capturing;
            public DateTime Time;
        }

        // The shape of List<T>'s own Where iterator.
        public sealed class EvenNumbers
        {
            private readonly List<int> _source;
            private List<int>.Enumerator _enumerator;
            private int _state;
            private int _current;

            public EvenNumbers(List<int> source) { _source = source; }

            public int Current => _current;

            public bool MoveNext()
            {
                if (_state == 0)
                {
                    _enumerator = _source.GetEnumerator();
                    _state = 1;
                }
                while (_enumerator.MoveNext())
                {
                    var item = _enumerator.Current;
                    if ((item & 1) != 0) continue;
                    _current = item;
                    return true;
                }
                _enumerator.Dispose();
                return false;
            }
        }

        public static class EntryPoint
        {
            private static readonly int[] s_inputs = [0, 1, 3, 40, 200, 70000, -5];

            public static int Trace() => 0;

            private static int Hash(string text)
            {
                var hash = 17u;
                foreach (var c in text) hash = hash * 31 + c;
                return (int)hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Narrowed(int input)
            {
                var narrow = new Narrow(unchecked((byte)input), input > 2, unchecked((char)input));
                narrow.U8 = unchecked((byte)(narrow.U8 + 200));
                narrow.I8 = unchecked((sbyte)(narrow.I8 + input));
                narrow.U16 = unchecked((ushort)(input * 3));
                narrow.I16 = unchecked((short)(input * 7));
                narrow.Flag = !narrow.Flag;
                narrow.Small = unchecked((Small)(input + 1));
                narrow.Signed = input > 3 ? Signed.High : Signed.Low;
                return narrow.U8 + narrow.I8 * 3L + narrow.U16 * 5L + narrow.I16 * 7L + narrow.C * 11L + (narrow.Flag ? 13 : 17) +
                    (int)narrow.Small * 19L + (int)narrow.Signed * 23L;
            }

            // Each round's object starts from zero.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long NarrowInLoop(int input)
            {
                long total = 0;
                for (var i = 0; i < 12; i++)
                {
                    var narrow = new Narrow(unchecked((byte)(input + i)), (i & 1) == 0, 'a');
                    if (narrow.Flag) narrow.I16 = unchecked((short)(input * i));
                    total = total * 3 + narrow.I16 + narrow.U8 + narrow.U16;
                }
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Structs(int input)
            {
                var holder = new Holder(new Point(input, 9));
                holder.Point = new Point(input + 1, 5);
                holder.Point.X += 4;
                holder.Point.Y = holder.Point.X * 2L;
                var copy = holder.Point;
                holder.Point.Bump(input);
                holder.Point.BumpCalled(2);
                return copy.Sum() * 1000 + holder.Point.Sum() * 10 + holder.Fixed.Sum() + holder.Point.X;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Cleared(int input)
            {
                long total = 0;
                for (var i = 0; i < 5; i++)
                {
                    var holder = new Holder();
                    total = total * 7 + holder.Point.X + holder.Outer.Inner.Y;
                    holder.Point.X = input + i;
                    holder.Outer.Inner.Y = i;
                    if (i == 3) holder.Point = default;
                    total += holder.Point.Sum() + holder.Outer.Inner.Sum();
                }
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Nested(int input)
            {
                var holder = new Holder();
                holder.Outer.Inner.X = input;
                holder.Outer.Inner.Bump(3);
                holder.Outer.Named.Text = "n" + input;
                holder.Outer.Named.Count = holder.Outer.Named.Text.Length;
                holder.Outer.Tag = unchecked((byte)(input + 255));
                holder.Named = holder.Outer.Named;
                holder.Outer.Named.Text = null;
                return holder.Outer.Inner.X + holder.Named.Text + holder.Named.Count + holder.Outer.Tag + (holder.Outer.Named.Text ?? "-") +
                    holder.Outer.Inner.ToString();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Enumerated(int input)
            {
                var source = new List<int> { input, 2, 3, 4, input * 2, 7 };
                long total = 0;
                var iterator = new EvenNumbers(source);
                while (iterator.MoveNext()) total = total * 31 + iterator.Current;
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long EnumeratedInLoop(int input)
            {
                var source = new List<int> { 1, 2, input, 6 };
                long total = 0;
                for (var round = 0; round < 3; round++)
                {
                    var iterator = new EvenNumbers(source);
                    while (iterator.MoveNext()) total = total * 5 + iterator.Current + round;
                }
                return total;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Add(ref Point point, int by) => point.X += by;

            // The address goes to a call that is not the struct's own.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Passed(int input)
            {
                var holder = new Holder();
                holder.Point.X = input;
                Add(ref holder.Point, 5);
                return holder.Point.X;
            }

            // A reference into the first round's object, which the second round's must not change.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Returned(int input)
            {
                var scratch = 0;
                ref var kept = ref scratch;
                for (var round = 0; round < 2; round++)
                {
                    var holder = new Holder();
                    holder.Point.X = input + round;
                    if (round == 0) kept = ref holder.Point.Self();
                }
                return kept;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Captured(int input)
            {
                var scratch = 0;
                var keeper = new Keeper { Kept = ref scratch };
                for (var round = 0; round < 2; round++)
                {
                    var values = new Values();
                    values.Capturing.Value = input + round;
                    if (round == 0) values.Capturing.Capture(out keeper);
                }
                return keeper.Kept;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Referenced(int input)
            {
                var scratch = 0;
                ref var kept = ref scratch;
                for (var round = 0; round < 2; round++)
                {
                    var holder = new Holder();
                    holder.Point.X = input + round;
                    if (round == 0) kept = ref holder.Point.X;
                }
                return kept;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Overlaps(int input)
            {
                var both = new Overlapping();
                both.Number = input;
                both.Bits = both.Bits + 1;
                return both.Bits;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Reinterpreted(int input)
            {
                var holder = new Holder();
                holder.Point.Y = input;
                Unsafe.As<Point, int>(ref holder.Point) = input * 2;
                return holder.Point.X;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Others(int input)
            {
                var values = new Values();
                var before = values.Maybe.HasValue;
                values.Maybe = input;
                values.Pair = (input, input * 3L);
                values.Pair.Item1 += 2;
                values.Money = input + 0.25m;
                values.Lanes = Vector128.Create(input, 1, 2, 3) + values.Lanes;
                values.Overlaid.Number = input;
                values.Three[1] = input + 6;
                values.Time = new DateTime(2000, 1, 1).AddDays(input);
                return before + "," + values.Maybe.GetValueOrDefault() + "," + values.Pair.Item1 + "," + values.Pair.Item2 + "," +
                    (values.Money * 2 == input * 2 + 0.5m) + "," + Vector128.Sum(values.Lanes) + "," + values.Overlaid.Bits + "," +
                    (values.Three[0] + values.Three[1]) + "," + values.Time.DayOfYear;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Guarded(int input)
            {
                var holder = new Holder();
                holder.Point.X = input;
                try
                {
                    holder.Point.X = checked(holder.Point.X * 100_000);
                    holder.Point.Y = 1;
                }
                catch (OverflowException)
                {
                    holder.Point.Y = holder.Point.X + 2;
                }
                finally
                {
                    holder.Point.Bump(1);
                }
                return holder.Point.Sum();
            }

            // Collections happen while the struct's references are only in the split object.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Collected(int input)
            {
                var total = 0;
                for (var i = 0; i < 50; i++)
                {
                    var holder = new Holder();
                    holder.Named.Text = new string('x', (input & 7) + i);
                    var garbage = new int[64];
                    garbage[i] = i;
                    GC.Collect(0);
                    total += holder.Named.Text.Length + garbage[i];
                }
                return total;
            }

            // The case's result for each input.
            public static int Run(int selector)
            {
                var hash = 17u;
                foreach (var input in s_inputs) hash = hash * 31 + (uint)Case(selector, input);
                return (int)hash;
            }

            private static int Case(int selector, int input) => selector switch
            {
                0 => unchecked((int)Narrowed(input)),
                1 => unchecked((int)NarrowInLoop(input)),
                2 => unchecked((int)Structs(input)),
                3 => unchecked((int)Cleared(input)),
                4 => Hash(Nested(input)),
                5 => unchecked((int)Enumerated(input)),
                6 => unchecked((int)EnumeratedInLoop(input)),
                7 => Passed(input),
                8 => Returned(input),
                9 => Captured(input),
                10 => Referenced(input),
                11 => Overlaps(input),
                12 => Reinterpreted(input),
                13 => Hash(Others(input)),
                14 => unchecked((int)Guarded(input)),
                _ => Collected(input),
            };
        }
        """;
}
