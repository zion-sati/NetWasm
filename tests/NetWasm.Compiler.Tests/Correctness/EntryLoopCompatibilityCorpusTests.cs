// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops that start a method, a finally or a catch: their closing test leads back to a block control also enters from
// outside, so on the first pass nothing the test finds holds yet, nor has the frame that keeps objects alive been
// entered. Null tests, bounds, divisors, an inner loop's element, and objects that only the loop, a struct argument or a constructed
// object holds, over a reference that is the only argument (any other is copied to a local ahead of the loop) and with an
// argument the loop assigns, at every preset against desktop.
public sealed class EntryLoopCompatibilityCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void TheFirstPassChecksWhatTheLoopsTestFindsLater(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "EntryLoopCompatibilityCorpus" + optimization,
            "NetWasm.Correctness.EntryLoops",
            """
            using System;
            using System.Runtime.CompilerServices;

            namespace NetWasm.Correctness.EntryLoops;

            public class Box { public int Value = 5; public Box? Next; public virtual int Read() => Value; }

            public struct Pair { public Box Held; public int Number; }

            public struct Single { public Box Held; }

            public static class EntryPoint
            {
                private static int _hash;
                private static int _left;
                private static int _mode;
                private static object? _kept;

                private static void Mix(int value) => _hash = unchecked((_hash ^ value) * 16777619);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool More() => --_left > 0;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Read(Box? box) { do { Mix(box!.Value); if (_mode > 3) Mix(_mode); if (!More()) return; } while (box != null); }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Write(Box? box) { do { box!.Value = 77; if (_mode > 3) Mix(_mode); if (!More()) return; } while (box != null); }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Call(Box? box) { do { Mix(box!.Read()); if (_mode > 3) Mix(_mode); if (!More()) return; } while (box != null); }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Length(int[]? values) { do { Mix(values!.Length); if (_mode > 3) Mix(_mode); if (!More()) return; } while (values != null); }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Walk(Box? box) { do { Mix(box!.Value); if (_mode > 3) Mix(_mode); box = box.Next; } while (box != null); }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Element(int[] values, int index)
                {
                    do { Mix(values[index]); if (_mode > 3) Mix(_mode); if (!More()) return; } while ((uint)index < (uint)values.Length);
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Divide(int divisor) { do { Mix(9 / divisor); if (_mode > 3) Mix(_mode); if (!More()) return; } while (divisor != 0); }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Sum(int[] values)
                {
                    do { for (var index = 0; index < _mode; index++) values[0] += index; values[0] = 5; } while (More());
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Finally(Box? box)
                {
                    try { Mix(1); }
                    finally { do { box!.Value = 78; if (_mode > 3) Mix(_mode); if (!More()) break; } while (box != null); }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Catch(Box? box)
                {
                    try { throw new InvalidOperationException(); }
                    catch (InvalidOperationException) { do { Mix(box!.Value); if (_mode > 3) Mix(_mode); if (!More()) break; } while (box != null); }
                }

                // A pass that returns before it allocates leaves the frame that keeps objects alive to the loop, and only the
                // loop holds these.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static bool Skip() => _mode == 9;

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Box Make(int value) => new() { Value = value, Next = new Box { Value = value + 1 } };

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Churn()
                {
                    for (var count = 0; count < 40; count++) _kept = new int[48];
                    GC.Collect();
                    for (var count = 0; count < 40; count++) _kept = new Box { Value = 999 };
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Keep()
                {
                    do { if (Skip()) return; var box = Make(_left); Churn(); Mix(box.Value + box.Next!.Value); } while (More());
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void KeepTwo()
                {
                    while (true)
                    {
                        if (Skip()) return;
                        var first = Make(_left);
                        var second = Make(_left + 5);
                        first.Next = second;
                        if (_mode > 3) Mix(_mode);
                        Churn();
                        Mix(first.Value + first.Next.Value + second.Next!.Value);
                        if (!More()) return;
                    }
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void KeepAcrossACatch()
                {
                    do
                    {
                        if (Skip()) return;
                        var box = Make(_left);
                        try { Churn(); if (_mode > 3) throw new InvalidOperationException(); }
                        catch (InvalidOperationException) { Churn(); Mix(box.Value); }
                        Mix(box.Next!.Value);
                    } while (More());
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Pair MakePair(int value) => new() { Held = Make(value), Number = value };

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Single MakeSingle(int value) => new() { Held = Make(value) };

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Take(Pair pair) => Mix(pair.Held.Value + pair.Held.Next!.Value + pair.Number);

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void TakeSingle(Single single) => Mix(single.Held.Value + single.Held.Next!.Value);

                // Only the argument holds these, and each pass after the first reads it after a collection.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void Pass(Pair pair) { do { Take(pair); Churn(); } while (More()); }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void PassSingle(Single single) { do { TakeSingle(single); Churn(); } while (More()); }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void PassBoth(Pair first, Pair second) { do { Take(first); Take(second); Churn(); } while (More()); }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void PassUntil(Single single) { while (true) { TakeSingle(single); if (!More()) return; Churn(); } }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static Pair Return(Pair pair) { do { if (_left == 1) return pair; Churn(); } while (More()); return default; }

                // The first block starts a loop around two blocks that jump into each other, each entered first by one path.
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void PassAround(Pair pair)
                {
                top:
                    Take(pair);
                    if (!More()) return;
                    if (_mode > 3) goto second;
                first:
                    Churn();
                    Mix(1);
                    if (!More()) return;
                    if ((_left & 1) == 0) goto top;
                second:
                    Churn();
                    Mix(2);
                    if (!More()) return;
                    if (_left % 3 == 0) goto top;
                    goto first;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void KeepAround()
                {
                top:
                    if (Skip()) return;
                    var box = Make(_left);
                    if (_mode > 3) goto second;
                first:
                    Churn();
                    Mix(box.Value + box.Next!.Value);
                    if (!More()) return;
                    if ((_left & 1) == 0) goto top;
                second:
                    Churn();
                    Mix(box.Next!.Value);
                    if (!More()) return;
                    if (_left % 3 == 0) goto top;
                    goto first;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static void ReadAround(Box? box)
                {
                top:
                    Mix(box!.Value);
                    if (!More()) return;
                    if (_mode > 3) goto second;
                first:
                    Mix(1);
                    if (!More()) return;
                    if (box != null) goto top;
                second:
                    Mix(2);
                    if (!More()) return;
                    if (box != null) goto top;
                    goto first;
                }

                // A constructor that stores new objects into one that has lived through collections.
                private sealed class Holder
                {
                    public Box? Held;

                    [MethodImpl(MethodImplOptions.NoInlining)]
                    public Holder(Box? box) { do { Held = box; Churn(); box = Make(_left + 20); } while (More()); }
                }

                private static void Try(Action action, int left)
                {
                    _left = left;
                    try { action(); Mix(1); }
                    catch (NullReferenceException) { Mix(2); }
                    catch (IndexOutOfRangeException) { Mix(3); }
                    catch (DivideByZeroException) { Mix(4); }
                }

                public static int Run(int input)
                {
                    _hash = unchecked((int)2166136261);
                    var box = new Box { Next = new Box { Value = input } };
                    Box? none = input < 100 ? null : box;
                    int[] values = [input, 2, 3];
                    int[]? noValues = input < 100 ? null : values;
                    foreach (var mode in new[] { 0, 5, 9 })
                    {
                        _mode = mode;
                        for (var left = 1; left < 4; left += 2)
                        {
                            Try(() => Read(none), left); Try(() => Read(box), left);
                            Try(() => Write(none), left); Try(() => Write(box), left);
                            Try(() => Call(none), left); Try(() => Call(box), left);
                            Try(() => Length(noValues), left); Try(() => Length(values), left);
                            Try(() => Walk(none), left); Try(() => Walk(box), left);
                            Try(() => Element(values, 1), left); Try(() => Element(values, input + 2), left); Try(() => Element(values, -1), left);
                            Try(() => Divide(noValues is null ? 0 : 1), left); Try(() => Divide(3), left);
                            Try(() => Sum(values), left); Mix(values[0]);
                            Try(() => Finally(none), left); Try(() => Finally(box), left);
                            Try(() => Catch(none), left); Try(() => Catch(box), left);
                            Try(Keep, left); Try(KeepTwo, left); Try(KeepAcrossACatch, left);
                            Try(() => Pass(MakePair(31)), left); Try(() => PassSingle(MakeSingle(32)), left);
                            Try(() => PassBoth(MakePair(33), MakePair(34)), left); Try(() => PassUntil(MakeSingle(35)), left);
                            Try(() => PassAround(MakePair(38)), left + 6); Try(KeepAround, left + 6);
                            Try(() => ReadAround(none), left + 6); Try(() => ReadAround(box), left + 6);
                            Try(() => { var pair = Return(MakePair(36)); Churn(); Take(pair); }, left);
                            Try(() => { var holder = new Holder(Make(37)); Churn(); Mix(holder.Held!.Value + holder.Held.Next!.Value); }, left);
                        }
                    }
                    return _hash;
                }

                public static int Trace() => 0;
            }
            """,
            [1, 7])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
        });
}
