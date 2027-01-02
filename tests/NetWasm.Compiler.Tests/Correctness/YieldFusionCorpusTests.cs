// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Iterators written with yield and read by a loop beside them, which leaves neither the object nor its state: with one
// yield, several, one in a loop inside a loop, and yield break; over an array, a list, references that keep allocating and
// nothing at all; generic, on an instance that may be null, of structs, and of values a store narrows. Their loops leave early, at a NaN, and by an
// exception thrown in the iterator, in the loop and by a read out of range. An iterator enumerated twice, handed on, kept
// in a field, disposed part way or moved by hand is an object as before. One made again in each round, one whose constructor throws the
// second time, and objects a finally closes through a virtual or an interface method run as they do on desktop. Every result matches desktop on every profile
// and target.
public sealed class YieldFusionCorpusTests(CorrectnessTestRunner runner)
{
    private const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.YieldFusion;

        public sealed class Node(string name, Node next)
        {
            public readonly string Name = name;
            public readonly Node Next = next;
        }

        public sealed class Bag(int[] items)
        {
            public IEnumerable<int> Odds() { foreach (var item in items) if ((item & 1) != 0) yield return item; }
            public IEnumerable<long> Between(int low, long high) { foreach (var item in items) if (item > low && item < high) yield return item * high; }
        }

        public sealed class Shelf<T>(List<T> items)
        {
            public IEnumerable<T> All(int step) { for (var i = 0; i < items.Count; i += step) yield return items[i]; }
        }

        public struct Weighted
        {
            public string Name;
            public double Weight;
            public short Rank;
        }

        public static class EntryPoint
        {
            private static IEnumerable<int> s_kept;

            public static int Run(int input) => input switch
            {
                0 => Odd(Values(23)) ^ Odd([]) ^ Odd([2]) ^ Odd([1]),
                1 => Counted(17) ^ Counted(0) ^ Counted(-3),
                2 => Pairs(Values(9)) ^ Pairs([int.MaxValue, int.MinValue]),
                3 => Few(5) ^ Few(-1),
                4 => Until(Values(20), 4) ^ Until(Values(20), 99) ^ Until([4], 4),
                5 => Generic(Values(12), 3) ^ Names(["a", "bb", "a", null], "a"),
                6 => Instance(new Bag(Values(15))) ^ Missing(),
                7 => Listed([3, 1, 4, 1, 5, 9, 2, 6]) ^ Listed([]),
                8 => Fibonacci(20) ^ Fibonacci(1) ^ Fibonacci(0),
                9 => Narrowed(300) ^ Widened(5),
                10 => Table(5, 4) ^ Table(0, 4) ^ Table(4, 0),
                11 => LeavesEarly(Values(30), 12) ^ LeavesEarly(Values(30), 9999),
                12 => Below(3.5) ^ Below(double.NaN) ^ Below(-1),
                13 => Throws(4) ^ Throws(40),
                14 => LoopThrows(Values(10), 5) ^ LoopThrows(Values(10), 77),
                15 => OutOfRange(Values(6), 9) ^ OutOfRange(Values(6), 6) ^ OutOfRange(null, 2),
                16 => Twice(Values(14)),
                17 => HandedOn(Values(14)) ^ Kept(Values(8)),
                18 => ByHand(Values(11)) ^ PartWay(Values(11)),
                19 => References(80),
                20 => Changing(6) ^ ChangedParameter(5),
                21 => Within(Values(7)) ^ Beside(Values(7), Values(5)),
                22 => InHandler(Values(9)) ^ InFinally(Values(9)),
                23 => Endless(50) ^ Empty(),
                24 => Between(new Bag(Values(15)), 3, 9) ^ BetweenMissing(0) ^ BetweenMissing(1),
                25 => Structs(6) ^ Structs(0),
                26 => RoundsOf(Values(9), 4) ^ RoundsOf([], 3) ^ RoundsThrow(Values(9), 3) ^ RoundsThrow(Values(9), 0),
                27 => FailingAgain(Values(9), 1) ^ FailingAgain(Values(9), 0) ^ FailingAgain(null, 5),
                28 => Closing(new Plain(Values(9)), 5) ^ Closing(new Derived(Values(9)), 5) ^ Closing(new Explicit(Values(9)), 99) ^ Closing(new Defaulted(Values(9)), 5),
                29 => ClosedByMe(Values(9), 0) ^ ClosedByMe(Values(9), 1) ^ ClosedByMe(Values(9), 2) ^ ClosedByMe(Values(9), 3),
                _ => Shelved(new([1.5, 2.5, 3.5, 4.5, 5.5]), 2) ^ Shelved(new([]), 1),
            };

            private static IEnumerable<int> OddOf(int[] values) { foreach (var x in values) if ((x & 1) != 0) yield return x; }
            private static IEnumerable<int> UpTo(int end) { for (var i = 0; i < end; i++) yield return i; }
            private static IEnumerable<int> Both(int[] values) { foreach (var x in values) { yield return x; yield return x + 1; } }
            private static IEnumerable<int> Three(int start) { yield return start; yield return start * 3; yield return start ^ 5; }
            private static IEnumerable<int> Before(int[] values, int end) { foreach (var x in values) { if (x == end) yield break; yield return x; } }
            private static IEnumerable<T> Other<T>(T[] values, T skipped)
            {
                foreach (var x in values) if (!EqualityComparer<T>.Default.Equals(x, skipped)) yield return x;
            }
            private static IEnumerable<int> Backwards(List<int> list) { for (var i = list.Count - 1; i >= 0; i--) yield return list[i]; }
            private static IEnumerable<int> Fib(int count)
            {
                var (a, b) = (0, 1);
                for (var i = 0; i < count; i++) { yield return a; (a, b) = (b, a + b); }
            }
            private static IEnumerable<sbyte> Small(int end) { for (var i = 0; i < end; i += 7) yield return (sbyte)i; }
            private static IEnumerable<long> Large(int count) { var x = 1L; while (count-- > 0) { yield return x; x = x * 1_000_003 + 7; } }
            private static IEnumerable<int> Cells(int rows, int columns)
            {
                for (var row = 0; row < rows; row++) for (var column = 0; column < columns; column++) yield return row * 10 + column;
            }
            private static IEnumerable<double> Steps(double end) { var x = 0.0; while (!(x >= end)) { if (x > 20) yield break; yield return x; x += 0.75; } }
            private static IEnumerable<int> Failing(int at) { for (var i = 0; i < 10; i++) { if (i == at) throw new InvalidOperationException("at " + i); yield return i; } }
            private static IEnumerable<int> First(int[] values, int count) { for (var i = 0; i < count; i++) yield return values[i]; }
            private static IEnumerable<Node> Chain(int count)
            {
                Node last = null;
                for (var i = 0; i < count; i++) { last = new Node("n" + i, i % 5 == 0 ? null : last); yield return last; }
            }
            private static IEnumerable<int> Down(int count) { while (count > 0) { yield return count; count -= 2; yield return -count; } }
            private static IEnumerable<int> Forever() { var x = 1; while (true) { yield return x; x = x * 5 % 97; } }
            private static IEnumerable<int> None() { yield break; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Odd(int[] values) { var hash = 1; foreach (var x in OddOf(values)) hash = Mix(hash, x); return hash; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Counted(int end) { var sum = 0L; foreach (var x in UpTo(end)) sum = sum * 3 + x; return (int)sum; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Pairs(int[] values) { var hash = 2; foreach (var x in Both(values)) hash = Mix(hash, x); return hash; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Few(int start) { var hash = 3; foreach (var x in Three(start)) hash = Mix(hash, x); return hash; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Until(int[] values, int end) { var hash = 4; foreach (var x in Before(values, end)) hash = Mix(hash, x); return hash; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Generic(int[] values, int skipped) { var hash = 5; foreach (var x in Other(values, skipped)) hash = Mix(hash, x); return hash; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Names(string[] values, string skipped) { var hash = 6; foreach (var x in Other(values, skipped)) hash = Mix(hash, x?.Length ?? -1); return hash; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Instance(Bag bag) { var hash = 7; foreach (var x in bag.Odds()) hash = Mix(hash, x); return hash; }

            private static int Missing() { try { return Instance(null); } catch (NullReferenceException) { return 70; } }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Listed(List<int> list) { var hash = 8; foreach (var x in Backwards(list)) hash = Mix(hash, x); return hash; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Fibonacci(int count) { var hash = 9; foreach (var x in Fib(count)) hash = Mix(hash, x); return hash; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Narrowed(int end) { var hash = 10; foreach (int x in Small(end)) hash = Mix(hash, x); return hash; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Widened(int count) { var hash = 11; foreach (var x in Large(count)) hash = Mix(hash, (int)(x >> 7)); return hash; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Table(int rows, int columns) { var hash = 12; foreach (var x in Cells(rows, columns)) hash = Mix(hash, x); return hash; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LeavesEarly(int[] values, int limit)
            {
                var sum = 0;
                foreach (var x in OddOf(values)) { sum += x; if (sum > limit) return -sum; }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Below(double end) { var hash = 13; foreach (var x in Steps(end)) hash = Mix(hash, (int)(x * 4)); return hash; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Throws(int at)
            {
                var hash = 14;
                try { foreach (var x in Failing(at)) hash = Mix(hash, x); }
                catch (InvalidOperationException failure) { hash = Mix(hash, failure.Message.Length); }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int LoopThrows(int[] values, int at)
            {
                var hash = 15;
                try { foreach (var x in OddOf(values)) { if (x == at) throw new ArgumentException("loop"); hash = Mix(hash, x); } }
                catch (ArgumentException) { hash = Mix(hash, -5); }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OutOfRange(int[] values, int count)
            {
                var hash = 16;
                try { foreach (var x in First(values, count)) hash = Mix(hash, x); }
                catch (IndexOutOfRangeException) { hash = Mix(hash, -6); }
                catch (NullReferenceException) { hash = Mix(hash, -7); }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Twice(int[] values)
            {
                var hash = 17;
                var odd = OddOf(values);
                foreach (var x in odd) hash = Mix(hash, x);
                values[0] = 101;
                foreach (var x in odd) hash = Mix(hash, x);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Consume(IEnumerable<int> values, int count)
            {
                var hash = 18;
                foreach (var x in values) { if (count-- == 0) break; hash = Mix(hash, x); }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int HandedOn(int[] values)
            {
                var hash = 19;
                var odd = OddOf(values);
                foreach (var x in odd) hash = Mix(hash, x);
                return Mix(hash, Consume(odd, 3)) ^ Consume(odd, 100);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Kept(int[] values)
            {
                var hash = 20;
                s_kept = Both(values);
                foreach (var x in s_kept) hash = Mix(hash, x);
                return Mix(hash, Consume(s_kept, 5));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ByHand(int[] values)
            {
                var hash = 21;
                var steps = OddOf(values).GetEnumerator();
                hash = Mix(hash, steps.Current);
                while (steps.MoveNext()) hash = Mix(hash, steps.Current);
                hash = Mix(hash, steps.MoveNext() ? 1 : 0);
                steps.Dispose();
                return Mix(hash, steps.MoveNext() ? 1 : steps.Current);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int PartWay(int[] values)
            {
                var hash = 22;
                using (var steps = Both(values).GetEnumerator())
                {
                    if (steps.MoveNext()) hash = Mix(hash, steps.Current);
                    if (steps.MoveNext()) hash = Mix(hash, steps.Current);
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int References(int count)
            {
                var hash = 23;
                foreach (var node in Chain(count))
                {
                    var garbage = new byte[2048];
                    if (count % 16 == 0) GC.Collect();
                    hash = Mix(hash, node.Name.Length + (node.Next?.Name.Length ?? 0) + garbage.Length);
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Changing(int count) { var hash = 24; foreach (var x in Down(count)) hash = Mix(hash, x); return hash; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ChangedParameter(int count)
            {
                var hash = 25;
                foreach (var x in UpTo(count)) { count += 3; hash = Mix(hash, x + count); }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Within(int[] values)
            {
                var hash = 26;
                foreach (var x in OddOf(values)) foreach (var y in UpTo(x)) hash = Mix(hash, x * y);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Beside(int[] left, int[] right)
            {
                var hash = 27;
                foreach (var x in OddOf(left)) hash = Mix(hash, x);
                foreach (var x in Both(right)) hash = Mix(hash, x);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InHandler(int[] values)
            {
                var hash = 28;
                try { throw new InvalidOperationException(); }
                catch (InvalidOperationException) { foreach (var x in OddOf(values)) hash = Mix(hash, x); }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InFinally(int[] values)
            {
                var hash = 29;
                try { hash = Mix(hash, values.Length); }
                finally { foreach (var x in Both(values)) hash = Mix(hash, x); }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Endless(int count)
            {
                var hash = 30;
                foreach (var x in Forever()) { if (count-- == 0) break; hash = Mix(hash, x); }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Empty() { var hash = 31; foreach (var x in None()) hash = Mix(hash, x); return hash; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Between(Bag bag, int low, long high)
            {
                var hash = 32;
                foreach (var x in bag.Between(low, high)) hash = Mix(hash, (int)x);
                return hash;
            }

            // The arguments are made before the receiver is looked at, so theirs is the exception where both would throw.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BetweenMissing(int divisor)
            {
                var hash = 33;
                Bag bag = divisor > 5 ? new Bag([1]) : null;
                try { foreach (var x in bag.Between(10 / divisor, 9)) hash = Mix(hash, (int)x); }
                catch (DivideByZeroException) { hash = Mix(hash, -8); }
                catch (NullReferenceException) { hash = Mix(hash, -9); }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Structs(int count)
            {
                var hash = 34;
                var list = new List<Weighted>();
                for (var i = 0; i < count; i++) list.Add(new Weighted { Name = new string('x', i), Weight = i * 0.5, Rank = (short)(i * 9000) });
                foreach (var x in new Shelf<Weighted>(list).All(1)) hash = Mix(Mix(Mix(hash, x.Name.Length), (int)(x.Weight * 2)), x.Rank);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Shelved(Shelf<double> shelf, int step)
            {
                var hash = 35;
                foreach (var x in shelf.All(step)) hash = Mix(hash, (int)(x * 2));
                return hash;
            }

            // The iterator, and the enumerator it reads, are made again on each round, after the last round's were disposed.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int RoundsOf(int[] values, int rounds)
            {
                var hash = 36;
                for (var round = 0; round < rounds; round++)
                {
                    IEnumerable<int> source = values;
                    foreach (var x in Doubled(source)) { if (x == round * 4) break; hash = Mix(hash, x); }
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int RoundsThrow(int[] values, int at)
            {
                var hash = 37;
                for (var round = 0; round < 3; round++)
                {
                    try { foreach (var x in Doubled(values)) { if (x == at * 2) throw new InvalidOperationException(); hash = Mix(hash, x); } }
                    catch (InvalidOperationException) { hash = Mix(hash, -round); }
                }
                return hash;
            }

            private static IEnumerable<int> Doubled(IEnumerable<int> source) { foreach (var x in source) yield return x * 2; }

            private static int s_closed;

            private class Cursor
            {
                public readonly int[] Items;
                public int Next;
                public Cursor(int[] items, int failsAt) { Items = items; if (s_closed == failsAt) throw new InvalidOperationException(); }
                public void Close() => s_closed = s_closed * 10 + Next + 1;
            }

            // The object is made again while the last one is held no longer, and the second time its constructor throws.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FailingAgain(int[] values, int failsAfter)
            {
                s_closed = 0;
                var hash = 38;
                for (var round = 0; round < 3; round++)
                {
                    Cursor held = null;
                    try
                    {
                        var made = new Cursor(values, failsAfter);
                        held = made;
                        while (made.Next < made.Items.Length && made.Next <= round) hash = Mix(hash, made.Items[made.Next++]);
                    }
                    catch (InvalidOperationException) { hash = Mix(hash, -round - 1); }
                    catch (NullReferenceException) { hash = Mix(hash, -20 - round); }
                    finally { if (held != null) held.Close(); }
                }
                return Mix(hash, s_closed);
            }

            public interface ICloses { void Close(); int Closed() => s_closed; void Mark() => s_closed += 100; }

            public class Plain(int[] items) : ICloses, IDisposable
            {
                public int[] Items = items;
                public virtual void Close() => s_closed += 1;
                public void Dispose() => Close();
            }

            public sealed class Derived(int[] items) : Plain(items) { public override void Close() => s_closed += 2; }

            public sealed class Explicit(int[] items) : Plain(items), ICloses { void ICloses.Close() => s_closed += 3; }

            public sealed class Defaulted(int[] items) : Plain(items) { }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Closing(Plain plain, int limit)
            {
                s_closed = 0;
                var hash = 39;
                foreach (var x in Closed(plain)) { if (x > limit) break; hash = Mix(hash, x); }
                return Mix(hash, s_closed);
            }

            private static IEnumerable<int> Closed(Plain plain)
            {
                using (plain) foreach (var x in plain.Items) yield return x;
            }

            // The object is of a class with an override, an explicit implementation of the interface or a default one's.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ClosedByMe(int[] values, int kind)
            {
                s_closed = 0;
                var sum = 0;
                if (kind == 0) { Plain held = null; try { var made = new Plain(values); held = made; sum = made.Items[3]; } finally { if (held != null) held.Close(); } }
                if (kind == 1) { Plain held = null; try { var made = new Derived(values); held = made; sum = made.Items[4]; } finally { if (held != null) held.Close(); } }
                if (kind == 2) { ICloses held = null; try { var made = new Explicit(values); held = made; sum = made.Items[5]; } finally { if (held != null) held.Close(); } }
                if (kind == 3) { ICloses held = null; try { var made = new Defaulted(values); held = made; sum = made.Items[60]; } catch (IndexOutOfRangeException) { sum = 7; } finally { if (held != null) held.Mark(); } }
                return Mix(sum, s_closed);
            }

            private static int[] Values(int count)
            {
                var values = new int[count];
                for (var index = 0; index < count; index++) values[index] = index * 7 % 11;
                return values;
            }

            private static int Mix(int hash, int value) => unchecked(hash * 31 + value);

            public static int Trace() => 0;
        }
        """;

    [Fact]
    public void IteratorsMatchDesktopAcrossCompilerProfilesAndTargets() =>
        runner.Run(new("YieldFusionCorpus", "NetWasm.Correctness.YieldFusion", Source, [.. Enumerable.Range(0, 31)])
        {
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });
}
