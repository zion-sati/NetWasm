// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Loops whose cleanup asks whether the enumerator is an IDisposable, as OfType's does, and loops that go on with one
// enumerator in a second loop, as SkipWhile does, against desktop .NET: what each disposes of and when, also where getting
// the enumerator throws, the list changes or the loop is left early, and what a cleanup stores that is read later. Then the
// enumerators that are a List's on some paths and another object on others, as in Zip and Concat, where a list may be empty.
public sealed class SequenceCleanupCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void CleanupsMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("SequenceCleanup", "NetWasm.Correctness.SequenceCleanup", Source, [.. Enumerable.Range(0, 68)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.SequenceCleanup;

        public class Item { public int Value; }

        public sealed class Special : Item { }

        // Its enumerator throws where it is told to, and logs that it was disposed of.
        public class Noted : IEnumerable
        {
            public int Fails = -1;
            public bool DisposeFails;

            public virtual IEnumerator GetEnumerator() => new Steps(this);

            public class Plain(Noted owner) : IEnumerator
            {
                private int _at = -1;
                public object Current => _at == owner.Fails ? throw new InvalidOperationException("current") : _at % 2 == 0 ? "s" + _at : _at;
                public bool MoveNext() => ++_at < 6;
                public void Reset() => _at = -1;
            }

            public sealed class Steps(Noted owner) : Plain(owner), IDisposable
            {
                private readonly Noted _owner = owner;
                public void Dispose()
                {
                    EntryPoint.Log += "d";
                    if (_owner.DisposeFails) throw new NotSupportedException("dispose");
                }
            }
        }

        public sealed class NotedPlain : Noted
        {
            public override IEnumerator GetEnumerator() => new Plain(this);
        }

        public static class EntryPoint
        {
            public static string Log = "";

            public static int Trace() => 0;

            public static int Run(int input)
            {
                Log = "";
                int result;
                try { result = Case(input); }
                catch (Exception exception) { result = 100_000 + Kind(exception); }
                return Log.Aggregate(result, static (sum, letter) => sum * 31 + letter);
            }

            private static int Kind(Exception exception) => exception switch
            {
                ArgumentNullException => 1,
                ArgumentException => 2,
                InvalidOperationException => 3,
                NotSupportedException => 4,
                FormatException => 5,
                NullReferenceException => 6,
                _ => 7,
            };

            private static List<object> Mixed() => [1, "two", null, 3L, "four", 5, "sixth"];
            // A source of each kind LINQ knows and of some it doesn't: null for any other number.
            [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
            static IEnumerable<Item> AnyKind(int kind) => kind switch
            {
                0 => Items(),
                1 => Items().ToArray(),
                2 => [],
                3 => new HashSet<Item>(Items()),
                4 => Items().Where(item => item is Special),
                5 => new Queue<Item>(Items()),
                6 => new List<Item>().AsReadOnly(),
                _ => null,
            };

            private static List<Item> Items() => [new Item { Value = 1 }, new Special { Value = 2 }, new Item { Value = 3 }, new Special { Value = 4 }, new Item { Value = 5 }];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static List<object> Nothing() => null;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static IEnumerator Refuses(int how) => how == 0 ? throw new ArgumentException("no") : new Noted().GetEnumerator();

            private static int Lengths(IEnumerable source)
            {
                var sum = 0;
                foreach (var text in source.OfType<string>()) sum = sum * 10 + text.Length;
                return sum;
            }

            private static IEnumerable<object> Every(IEnumerable source)
            {
                foreach (var item in source) yield return item;
            }

            private static int Pairs(List<Item> first, List<Item> second)
            {
                var sum = 0;
                foreach (var (one, other) in first.Zip(second)) sum = sum * 7 + one.Value * other.Value;
                return sum;
            }

            private static int Joined(List<Item> first, List<Item> second)
            {
                var sum = 0;
                foreach (var item in first.Concat(second)) sum = sum * 7 + item.Value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static IEnumerator<Item> Other(int how)
            {
                if (how == 0) return null;
                return Steps();

                static IEnumerator<Item> Steps()
                {
                    try { yield return new Item { Value = 8 }; yield return new Item { Value = 9 }; }
                    finally { Log += "o"; }
                }
            }

            // A List's enumerator, another one, or none.
            private static int Chosen(List<Item> list, int how)
            {
                var sum = 0;
                IEnumerator<Item> held = null;
                try
                {
                    if (how == 0) held = list.GetEnumerator(); else held = Other(how - 1);
                    while (held.MoveNext()) sum = sum * 10 + held.Current.Value;
                    if (held.MoveNext()) sum += 1000;
                }
                finally { if (held != null) { held.Dispose(); Log += "h"; } }
                return sum;
            }

            private static int Case(int input)
            {
                var sum = 0;
                switch (input)
                {
                    case 0: return Lengths(Mixed());
                    case 1: return Lengths(new List<object>()) + 7;
                    case 2: return Lengths(Mixed().ToArray());
                    case 3: return Lengths(Nothing());
                    case 4: return Lengths(new Noted());
                    case 5: return Lengths(new NotedPlain());
                    case 6: return Lengths(new Noted { Fails = 3 });
                    case 7: return Lengths(new Noted { DisposeFails = true });
                    case 8: return Lengths(new Noted { Fails = 2, DisposeFails = true });
                    case 9:
                        foreach (var item in Items().OfType<Special>()) { sum += item.Value; if (sum > 1) break; }
                        return sum;
                    case 10:
                        var changed = Items();
                        foreach (var item in changed.OfType<Special>()) { sum += item.Value; changed.Add(item); }
                        return sum;
                    case 11:
                        try { foreach (var item in Items().OfType<Special>()) { sum += item.Value; if (item.Value == 4) throw new FormatException(); } }
                        catch (FormatException) { sum += 50; }
                        return sum;
                    case 12:
                        foreach (var number in Mixed().OfType<int>()) sum = sum * 10 + number;
                        return sum;
                    case 13:
                        foreach (var text in new Noted().OfType<string>()) { Log += text; if (text == "s2") break; }
                        return 3;
                    case 14:
                        foreach (var outer in Items().OfType<Special>()) foreach (var inner in Items().OfType<Special>()) sum = sum * 3 + outer.Value * inner.Value;
                        return sum;
                    case 15: return Items().OfType<Special>().Where(static item => item.Value > 2).First().Value;
                    case 16: return Items().OfType<Special>().Count() + Items().OfType<Noted>().Count();
                    case 17:
                        foreach (var item in Items().SkipWhile(static item => item.Value < 3)) sum = sum * 10 + item.Value;
                        return sum;
                    case 18:
                        foreach (var item in Items().SkipWhile(static item => item.Value < 30)) sum += item.Value;
                        foreach (var item in new List<Item>().SkipWhile(static item => item.Value < 30)) sum += item.Value;
                        return sum + 9;
                    case 19:
                        foreach (var item in Items().SkipWhile(static item => item.Value == 3 ? throw new FormatException() : true)) sum += item.Value;
                        return sum;
                    case 20:
                        var grown = Items();
                        foreach (var item in grown.SkipWhile(static item => item.Value < 3)) { sum += item.Value; if (sum == 7) grown.Clear(); }
                        return sum;
                    case 21:
                        foreach (var item in Every(new Noted()).SkipWhile(static item => item is not string { Length: 2 } text || text != "s2")) Log += item;
                        return 21;
                    case 22:
                        foreach (var item in Every(new Noted { Fails = 4 }).SkipWhile(static item => item is string)) Log += item;
                        return 22;
                    case 23:
                    case 24:
                    {
                        IEnumerator held = null;
                        try { held = input == 23 ? ((IEnumerable)Mixed()).GetEnumerator() : ((IEnumerable)Nothing()).GetEnumerator(); while (held.MoveNext()) sum++; }
                        finally { (held as IDisposable)?.Dispose(); Log += "f"; }
                        return sum;
                    }
                    case 25:
                    case 26:
                    {
                        // The cleanup stores what is read after it, also where the enumerator was never there.
                        IDisposable seen = new Noted.Steps(new Noted());
                        IEnumerator held = null;
                        try
                        {
                            try { held = Refuses(input - 25); while (held.MoveNext()) sum++; throw new FormatException(); }
                            finally { seen = held as IDisposable; if (seen != null) seen.Dispose(); }
                        }
                        catch (Exception exception) { sum += exception.Message.Length; }
                        return sum * 2 + (seen is null ? 0 : 1);
                    }
                    case 27:
                    {
                        // Two enumerators in one local, one after the other.
                        IEnumerator held = null;
                        try
                        {
                            held = ((IEnumerable)Mixed()).GetEnumerator();
                            while (held.MoveNext()) if (held.Current is string text) sum += text.Length;
                            held = new Noted().GetEnumerator();
                            while (held.MoveNext()) if (held.Current is string text) sum += text.Length;
                        }
                        finally { (held as IDisposable)?.Dispose(); }
                        return sum;
                    }
                    case 28:
                    {
                        // One enumerator in two locals: a step of either is one of both.
                        IEnumerable<Item> source = Items();
                        using var first = source.GetEnumerator();
                        var second = first;
                        while (first.MoveNext()) { sum = sum * 10 + first.Current.Value; if (second.MoveNext()) sum = sum * 10 + second.Current.Value; }
                        return sum;
                    }
                    case 29:
                        foreach (var item in (input > 5 ? (IEnumerable)Items() : Mixed().ToArray()).OfType<Item>()) sum += item.Value;
                        return sum;
                    case 30:
                        foreach (var item in Every(Items()).OfType<Special>()) sum += item.Value;
                        return sum;
                    case 32: return Pairs(Items(), Items()) + Pairs(Items(), Items().GetRange(0, 2)) + Pairs(Items().GetRange(1, 3), Items());
                    case 33: return Pairs([], Items()) + Pairs(Items(), []) + Pairs([], []) + 4;
                    case 34:
                        var (left, right) = (Items(), Items());
                        foreach (var (one, other) in left.Zip(right)) { sum += one.Value * other.Value; if (sum == 5) right.RemoveAt(4); }
                        return sum;
                    case 35:
                        try { foreach (var (one, other) in Items().Zip(Items())) { sum += one.Value + other.Value; if (sum > 5) throw new FormatException(); } }
                        catch (FormatException) { sum += 50; }
                        foreach (var (one, other) in Items().Zip(Items())) { sum += one.Value - other.Value; if (one is Special) break; }
                        return sum;
                    case 36:
                        for (var round = 0; round < 4; round++) sum = sum * 3 + Pairs(round % 2 == 0 ? Items() : [], round < 2 ? Items() : []);
                        return sum;
                    case 37: return Joined(Items(), Items()) ^ Joined([], Items()) ^ Joined(Items(), []);
                    case 38: return Joined([], []) + 3;
                    case 39:
                        var last = Items();
                        foreach (var item in Items().Concat(last)) { sum += item.Value; if (sum == 16) last.Add(item); }
                        return sum;
                    case 40:
                        foreach (var item in Items().Concat(Every(Items()).Cast<Item>())) { sum = sum * 3 + item.Value; if (sum > 5000) break; }
                        return sum;
                    case 41: return Chosen(Items(), 0);
                    case 42: return Chosen(Items(), 1);
                    case 43: return Chosen(Items(), 2);
                    case 44: return Chosen(null, 0);
                    case 45:
                    {
                        // Each box is another enumerator, and one begun again starts at the first item.
                        IEnumerator<Item> held = Other(1);
                        for (var round = 0; round < 3; round++)
                        {
                            for (var step = 0; step <= round && held.MoveNext(); step++) sum = sum * 10 + held.Current.Value;
                            held = Items().GetEnumerator();
                        }
                        return held.MoveNext() ? sum * 10 + held.Current.Value : sum;
                    }
                    case 46:
                    {
                        // Null again after a box, and a box after that.
                        IEnumerator<Item> held = Other(1);
                        for (var round = 0; round < 4; round++)
                        {
                            if (held != null && held.MoveNext()) sum = sum * 10 + held.Current.Value;
                            if (held == null) held = Items().GetEnumerator(); else held = null;
                        }
                        return held == null ? sum : -sum;
                    }
                    case 47:
                        foreach (var item in Items().OfType<Special>().ToList().Concat<Item>(Items())) sum = sum * 3 + item.Value;
                        foreach (var item in new List<Special>().Concat<Item>(Items())) sum = sum * 3 + item.Value;
                        foreach (var item in Items().Concat(new List<Special>())) sum = sum * 3 + item.Value;
                        return sum;
                    case 48:
                        foreach (var item in Items().Concat(Items().GetRange(1, 2)).Concat([]).Concat(Items().GetRange(4, 1))) sum = sum * 3 + item.Value;
                        return sum;
                    case 49:
                        foreach (var number in new[] { 4, 1 }.Concat([3, 7, 2]).Concat(Enumerable.Range(5, 2))) sum = sum * 10 + number;
                        return sum;
                    case 50:
                        foreach (var item in Items().Concat(Every(new Noted { Fails = 2 }).OfType<Item>())) sum = sum * 3 + item.Value;
                        return sum;
                    case 51:
                        foreach (var item in Every(Items()).Cast<Item>().Concat(Items())) { sum += item.Value; if (sum == 18) throw new FormatException(); }
                        return sum;
                    case 52:
                        foreach (var outer in Items().Concat(Items())) foreach (var inner in Items().Concat([outer])) { sum = sum * 3 + inner.Value; if (inner is Special) break; }
                        return sum;
                    case 53:
                        foreach (var item in Items().Concat((IEnumerable<Item>)(object)Nothing())) sum += item.Value;
                        return sum;
                    case 54:
                        foreach (var (one, other) in Items().Concat(Items()).Zip(Items().Concat([new Item { Value = 6 }]))) sum = sum * 3 + one.Value * other.Value;
                        return sum;
                    case 55:
                        foreach (var number in Enumerable.Range(3, 9).Take(2).Concat(Enumerable.Range(1, 9).Skip(7).Take(3))) sum = sum * 10 + number;
                        for (var count = 0; count < 5; count++) foreach (var item in Items().Take(count)) sum = sum * 3 + item.Value;
                        return sum;
                    case 56:
                    {
                        // Three kinds of enumerators in one local, one after the other, twice.
                        IEnumerator<Item> held = null;
                        for (var round = 0; round < 7; round++)
                        {
                            held?.Dispose();
                            held = (round % 4) switch { 0 => Items().GetEnumerator(), 1 => ((IEnumerable<Item>)new List<Special> { new() { Value = 7 } }).GetEnumerator(), 2 => Other(1), _ => null };
                            while (held != null && held.MoveNext()) sum = unchecked(sum * 5 + held.Current.Value);
                        }
                        return sum;
                    }
                    case 57:
                    {
                        // A state that counts to a few numbers, and what is worked out from it, in a loop left early.
                        var state = 1;
                        while (state < 9)
                        {
                            var source = state++ - 1;
                            var list = source == 0 ? Items() : source == 1 ? Items().GetRange(0, input - 55) : null;
                            if (list == null) break;
                            foreach (var item in list) sum = sum * 3 + item.Value * state;
                        }
                        return sum * 10 + state;
                    }
                    case 58:
                        for (var kind = 0; kind < 7; kind++) foreach (var item in AnyKind(kind).Where(item => item.Value != 2)) sum = unchecked(sum * 5 + item.Value);
                        return sum;
                    case 59:
                        for (var kind = 0; kind < 7; kind++) foreach (var number in AnyKind(kind).Select(item => item.Value + kind)) sum = unchecked(sum * 5 + number);
                        return sum;
                    case 60:
                        for (var kind = 0; kind < 7; kind++) foreach (var item in AnyKind(kind).Cast<object>()) sum = unchecked(sum * 5 + ((Item)item).Value);
                        return sum;
                    case 61:
                        for (var kind = 0; kind < 7; kind++) foreach (var item in AnyKind(kind).Where(item => item.Value > 1).Select(item => item).Take(2)) sum = unchecked(sum * 5 + item.Value);
                        return sum;
                    case 62:
                        foreach (var item in AnyKind(8).Where(item => item.Value > 0)) sum += item.Value;
                        return sum;
                    case 63:
                        // Left early, and by an exception, with whichever iterator it was.
                        for (var kind = 0; kind < 7; kind++)
                        {
                            try
                            {
                                foreach (var item in AnyKind(kind).Where(item => item.Value < 9))
                                {
                                    if (item.Value == kind) break;
                                    if (item.Value == 3) throw new FormatException();
                                    sum = unchecked(sum * 5 + item.Value);
                                }
                            }
                            catch (FormatException) { sum++; }
                        }
                        return sum;
                    case 64:
                    {
                        // Two enumerators of one class read by turns, of arrays of different lengths, the shorter first and last.
                        int[] few = [4, 1, 7], many = [2, 9, 3, 8, 6];
                        foreach (var (one, other) in few.Zip(many)) sum = sum * 7 + one * other;
                        foreach (var (one, other) in many.Zip(few)) sum = unchecked(sum * 7 + one - other);
                        foreach (var (one, other) in many.Zip(many)) sum = unchecked(sum * 3 + one + other);
                        return sum;
                    }
                    case 65:
                    {
                        int[] few = [4, 1, 7];
                        foreach (var one in few) foreach (var (other, third) in few.Zip(few)) { if (other == one) break; sum = unchecked(sum * 5 + one * other - third); }
                        return sum;
                    }
                    case 66:
                    {
                        IEnumerable<int> few = new[] { 4, 1, 7 }, many = new[] { 2, 9, 3, 8, 6 };
                        using var one = few.GetEnumerator();
                        using var other = many.GetEnumerator();
                        while (other.MoveNext()) { sum = unchecked(sum * 7 + other.Current); if (one.MoveNext()) sum += one.Current; }
                        return sum;
                    }
                    case 67:
                    {
                        // The older one is read again where the newer one's loop has ended by an exception.
                        IEnumerable<int> few = new[] { 4, 1, 7 };
                        using var one = few.GetEnumerator();
                        one.MoveNext();
                        try { foreach (var number in few) { sum = sum * 7 + number; if (number == 1) throw new FormatException(); } }
                        catch (FormatException) when (one.Current == 4) { sum = sum * 7 + one.Current; }
                        return one.MoveNext() ? sum * 7 + one.Current : sum;
                    }
                    default:
                        foreach (var number in new[] { 5, 1, 7, 2 }.SkipWhile(static number => number != 1)) sum = sum * 10 + number;
                        foreach (var number in Enumerable.Range(0, 9).SkipWhile(static number => number < 7)) sum = sum * 10 + number;
                        return sum;
                }
            }
        }
        """;
}
