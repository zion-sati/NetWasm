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
        runner.Run(new("SequenceCleanup", "NetWasm.Correctness.SequenceCleanup", Source, [.. Enumerable.Range(0, 77)])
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

            private static int Case(int input) => input switch
            {
                0 => Case0(),
                1 => Case1(),
                2 => Case2(),
                3 => Case3(),
                4 => Case4(),
                5 => Case5(),
                6 => Case6(),
                7 => Case7(),
                8 => Case8(),
                9 => Case9(),
                10 => Case10(),
                11 => Case11(),
                12 => Case12(),
                13 => Case13(),
                14 => Case14(),
                15 => Case15(),
                16 => Case16(),
                17 => Case17(),
                18 => Case18(),
                19 => Case19(),
                20 => Case20(),
                21 => Case21(),
                22 => Case22(),
                23 or 24 => Case23(input),
                25 or 26 => Case25(input),
                27 => Case27(),
                28 => Case28(),
                29 => Case29(input),
                30 => Case30(),
                32 => Case32(),
                33 => Case33(),
                34 => Case34(),
                35 => Case35(),
                36 => Case36(),
                37 => Case37(),
                38 => Case38(),
                39 => Case39(),
                40 => Case40(),
                41 => Case41(),
                42 => Case42(),
                43 => Case43(),
                44 => Case44(),
                45 => Case45(),
                46 => Case46(),
                47 => Case47(),
                48 => Case48(),
                49 => Case49(),
                50 => Case50(),
                51 => Case51(),
                52 => Case52(),
                53 => Case53(),
                54 => Case54(),
                55 => Case55(),
                56 => Case56(),
                57 => Case57(input),
                58 => Case58(),
                59 => Case59(),
                60 => Case60(),
                61 => Case61(),
                62 => Case62(),
                63 => Case63(),
                64 => Case64(),
                65 => Case65(),
                66 => Case66(),
                67 => Case67(),
                68 => Case68(),
                69 => Case69(),
                70 => Case70(),
                71 => Case71(),
                72 => Case72(),
                73 => Case73(),
                74 => Case74(),
                75 => Case75(),
                76 => Case76(),
                _ => CaseLast(),
            };

            private static int Case0()
            {
                return Lengths(Mixed());
            }

            private static int Case1()
            {
                return Lengths(new List<object>()) + 7;
            }

            private static int Case2()
            {
                return Lengths(Mixed().ToArray());
            }

            private static int Case3()
            {
                return Lengths(Nothing());
            }

            private static int Case4()
            {
                return Lengths(new Noted());
            }

            private static int Case5()
            {
                return Lengths(new NotedPlain());
            }

            private static int Case6()
            {
                return Lengths(new Noted { Fails = 3 });
            }

            private static int Case7()
            {
                return Lengths(new Noted { DisposeFails = true });
            }

            private static int Case8()
            {
                return Lengths(new Noted { Fails = 2, DisposeFails = true });
            }

            private static int Case9()
            {
                var sum = 0;
                foreach (var item in Items().OfType<Special>()) { sum += item.Value; if (sum > 1) break; }
                return sum;
            }

            private static int Case10()
            {
                var sum = 0;
                var changed = Items();
                foreach (var item in changed.OfType<Special>()) { sum += item.Value; changed.Add(item); }
                return sum;
            }

            private static int Case11()
            {
                var sum = 0;
                try { foreach (var item in Items().OfType<Special>()) { sum += item.Value; if (item.Value == 4) throw new FormatException(); } }
                catch (FormatException) { sum += 50; }
                return sum;
            }

            private static int Case12()
            {
                var sum = 0;
                foreach (var number in Mixed().OfType<int>()) sum = sum * 10 + number;
                return sum;
            }

            private static int Case13()
            {
                foreach (var text in new Noted().OfType<string>()) { Log += text; if (text == "s2") break; }
                return 3;
            }

            private static int Case14()
            {
                var sum = 0;
                foreach (var outer in Items().OfType<Special>()) foreach (var inner in Items().OfType<Special>()) sum = sum * 3 + outer.Value * inner.Value;
                return sum;
            }

            private static int Case15()
            {
                return Items().OfType<Special>().Where(static item => item.Value > 2).First().Value;
            }

            private static int Case16()
            {
                return Items().OfType<Special>().Count() + Items().OfType<Noted>().Count();
            }

            private static int Case17()
            {
                var sum = 0;
                foreach (var item in Items().SkipWhile(static item => item.Value < 3)) sum = sum * 10 + item.Value;
                return sum;
            }

            private static int Case18()
            {
                var sum = 0;
                foreach (var item in Items().SkipWhile(static item => item.Value < 30)) sum += item.Value;
                foreach (var item in new List<Item>().SkipWhile(static item => item.Value < 30)) sum += item.Value;
                return sum + 9;
            }

            private static int Case19()
            {
                var sum = 0;
                foreach (var item in Items().SkipWhile(static item => item.Value == 3 ? throw new FormatException() : true)) sum += item.Value;
                return sum;
            }

            private static int Case20()
            {
                var sum = 0;
                var grown = Items();
                foreach (var item in grown.SkipWhile(static item => item.Value < 3)) { sum += item.Value; if (sum == 7) grown.Clear(); }
                return sum;
            }

            private static int Case21()
            {
                foreach (var item in Every(new Noted()).SkipWhile(static item => item is not string { Length: 2 } text || text != "s2")) Log += item;
                return 21;
            }

            private static int Case22()
            {
                foreach (var item in Every(new Noted { Fails = 4 }).SkipWhile(static item => item is string)) Log += item;
                return 22;
            }

            private static int Case23(int input)
            {
                var sum = 0;
                IEnumerator held = null;
                try { held = input == 23 ? ((IEnumerable)Mixed()).GetEnumerator() : ((IEnumerable)Nothing()).GetEnumerator(); while (held.MoveNext()) sum++; }
                finally { (held as IDisposable)?.Dispose(); Log += "f"; }
                return sum;
            }

            private static int Case25(int input)
            {
                var sum = 0;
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

            private static int Case27()
            {
                var sum = 0;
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

            private static int Case28()
            {
                var sum = 0;
                // One enumerator in two locals: a step of either is one of both.
                IEnumerable<Item> source = Items();
                using var first = source.GetEnumerator();
                var second = first;
                while (first.MoveNext()) { sum = sum * 10 + first.Current.Value; if (second.MoveNext()) sum = sum * 10 + second.Current.Value; }
                return sum;
            }

            private static int Case29(int input)
            {
                var sum = 0;
                foreach (var item in (input > 5 ? (IEnumerable)Items() : Mixed().ToArray()).OfType<Item>()) sum += item.Value;
                return sum;
            }

            private static int Case30()
            {
                var sum = 0;
                foreach (var item in Every(Items()).OfType<Special>()) sum += item.Value;
                return sum;
            }

            private static int Case32()
            {
                return Pairs(Items(), Items()) + Pairs(Items(), Items().GetRange(0, 2)) + Pairs(Items().GetRange(1, 3), Items());
            }

            private static int Case33()
            {
                return Pairs([], Items()) + Pairs(Items(), []) + Pairs([], []) + 4;
            }

            private static int Case34()
            {
                var sum = 0;
                var (left, right) = (Items(), Items());
                foreach (var (one, other) in left.Zip(right)) { sum += one.Value * other.Value; if (sum == 5) right.RemoveAt(4); }
                return sum;
            }

            private static int Case35()
            {
                var sum = 0;
                try { foreach (var (one, other) in Items().Zip(Items())) { sum += one.Value + other.Value; if (sum > 5) throw new FormatException(); } }
                catch (FormatException) { sum += 50; }
                foreach (var (one, other) in Items().Zip(Items())) { sum += one.Value - other.Value; if (one is Special) break; }
                return sum;
            }

            private static int Case36()
            {
                var sum = 0;
                for (var round = 0; round < 4; round++) sum = sum * 3 + Pairs(round % 2 == 0 ? Items() : [], round < 2 ? Items() : []);
                return sum;
            }

            private static int Case37()
            {
                return Joined(Items(), Items()) ^ Joined([], Items()) ^ Joined(Items(), []);
            }

            private static int Case38()
            {
                return Joined([], []) + 3;
            }

            private static int Case39()
            {
                var sum = 0;
                var last = Items();
                foreach (var item in Items().Concat(last)) { sum += item.Value; if (sum == 16) last.Add(item); }
                return sum;
            }

            private static int Case40()
            {
                var sum = 0;
                foreach (var item in Items().Concat(Every(Items()).Cast<Item>())) { sum = sum * 3 + item.Value; if (sum > 5000) break; }
                return sum;
            }

            private static int Case41()
            {
                return Chosen(Items(), 0);
            }

            private static int Case42()
            {
                return Chosen(Items(), 1);
            }

            private static int Case43()
            {
                return Chosen(Items(), 2);
            }

            private static int Case44()
            {
                return Chosen(null, 0);
            }

            private static int Case45()
            {
                var sum = 0;
                // Each box is another enumerator, and one begun again starts at the first item.
                IEnumerator<Item> held = Other(1);
                for (var round = 0; round < 3; round++)
                {
                    for (var step = 0; step <= round && held.MoveNext(); step++) sum = sum * 10 + held.Current.Value;
                    held = Items().GetEnumerator();
                }
                return held.MoveNext() ? sum * 10 + held.Current.Value : sum;
            }

            private static int Case46()
            {
                var sum = 0;
                // Null again after a box, and a box after that.
                IEnumerator<Item> held = Other(1);
                for (var round = 0; round < 4; round++)
                {
                    if (held != null && held.MoveNext()) sum = sum * 10 + held.Current.Value;
                    if (held == null) held = Items().GetEnumerator(); else held = null;
                }
                return held == null ? sum : -sum;
            }

            private static int Case47()
            {
                var sum = 0;
                foreach (var item in Items().OfType<Special>().ToList().Concat<Item>(Items())) sum = sum * 3 + item.Value;
                foreach (var item in new List<Special>().Concat<Item>(Items())) sum = sum * 3 + item.Value;
                foreach (var item in Items().Concat(new List<Special>())) sum = sum * 3 + item.Value;
                return sum;
            }

            private static int Case48()
            {
                var sum = 0;
                foreach (var item in Items().Concat(Items().GetRange(1, 2)).Concat([]).Concat(Items().GetRange(4, 1))) sum = sum * 3 + item.Value;
                return sum;
            }

            private static int Case49()
            {
                var sum = 0;
                foreach (var number in new[] { 4, 1 }.Concat([3, 7, 2]).Concat(Enumerable.Range(5, 2))) sum = sum * 10 + number;
                return sum;
            }

            private static int Case50()
            {
                var sum = 0;
                foreach (var item in Items().Concat(Every(new Noted { Fails = 2 }).OfType<Item>())) sum = sum * 3 + item.Value;
                return sum;
            }

            private static int Case51()
            {
                var sum = 0;
                foreach (var item in Every(Items()).Cast<Item>().Concat(Items())) { sum += item.Value; if (sum == 18) throw new FormatException(); }
                return sum;
            }

            private static int Case52()
            {
                var sum = 0;
                foreach (var outer in Items().Concat(Items())) foreach (var inner in Items().Concat([outer])) { sum = sum * 3 + inner.Value; if (inner is Special) break; }
                return sum;
            }

            private static int Case53()
            {
                var sum = 0;
                foreach (var item in Items().Concat((IEnumerable<Item>)(object)Nothing())) sum += item.Value;
                return sum;
            }

            private static int Case54()
            {
                var sum = 0;
                foreach (var (one, other) in Items().Concat(Items()).Zip(Items().Concat([new Item { Value = 6 }]))) sum = sum * 3 + one.Value * other.Value;
                return sum;
            }

            private static int Case55()
            {
                var sum = 0;
                foreach (var number in Enumerable.Range(3, 9).Take(2).Concat(Enumerable.Range(1, 9).Skip(7).Take(3))) sum = sum * 10 + number;
                for (var count = 0; count < 5; count++) foreach (var item in Items().Take(count)) sum = sum * 3 + item.Value;
                return sum;
            }

            private static int Case56()
            {
                var sum = 0;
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

            private static int Case57(int input)
            {
                var sum = 0;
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

            private static int Case58()
            {
                var sum = 0;
                for (var kind = 0; kind < 7; kind++) foreach (var item in AnyKind(kind).Where(item => item.Value != 2)) sum = unchecked(sum * 5 + item.Value);
                return sum;
            }

            private static int Case59()
            {
                var sum = 0;
                for (var kind = 0; kind < 7; kind++) foreach (var number in AnyKind(kind).Select(item => item.Value + kind)) sum = unchecked(sum * 5 + number);
                return sum;
            }

            private static int Case60()
            {
                var sum = 0;
                for (var kind = 0; kind < 7; kind++) foreach (var item in AnyKind(kind).Cast<object>()) sum = unchecked(sum * 5 + ((Item)item).Value);
                return sum;
            }

            private static int Case61()
            {
                var sum = 0;
                for (var kind = 0; kind < 7; kind++) foreach (var item in AnyKind(kind).Where(item => item.Value > 1).Select(item => item).Take(2)) sum = unchecked(sum * 5 + item.Value);
                return sum;
            }

            private static int Case62()
            {
                var sum = 0;
                foreach (var item in AnyKind(8).Where(item => item.Value > 0)) sum += item.Value;
                return sum;
            }

            private static int Case63()
            {
                var sum = 0;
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
            }

            private static int Case64()
            {
                var sum = 0;
                // Two enumerators of one class read by turns, of arrays of different lengths, the shorter first and last.
                int[] few = [4, 1, 7], many = [2, 9, 3, 8, 6];
                foreach (var (one, other) in few.Zip(many)) sum = sum * 7 + one * other;
                foreach (var (one, other) in many.Zip(few)) sum = unchecked(sum * 7 + one - other);
                foreach (var (one, other) in many.Zip(many)) sum = unchecked(sum * 3 + one + other);
                return sum;
            }

            private static int Case65()
            {
                var sum = 0;
                int[] few = [4, 1, 7];
                foreach (var one in few) foreach (var (other, third) in few.Zip(few)) { if (other == one) break; sum = unchecked(sum * 5 + one * other - third); }
                return sum;
            }

            private static int Case66()
            {
                var sum = 0;
                IEnumerable<int> few = new[] { 4, 1, 7 }, many = new[] { 2, 9, 3, 8, 6 };
                using var one = few.GetEnumerator();
                using var other = many.GetEnumerator();
                while (other.MoveNext()) { sum = unchecked(sum * 7 + other.Current); if (one.MoveNext()) sum += one.Current; }
                return sum;
            }

            private static int Case67()
            {
                var sum = 0;
                // The older one is read again where the newer one's loop has ended by an exception.
                IEnumerable<int> few = new[] { 4, 1, 7 };
                using var one = few.GetEnumerator();
                one.MoveNext();
                try { foreach (var number in few) { sum = sum * 7 + number; if (number == 1) throw new FormatException(); } }
                catch (FormatException) when (one.Current == 4) { sum = sum * 7 + one.Current; }
                return one.MoveNext() ? sum * 7 + one.Current : sum;
            }

            private static int Case68()
            {
                var sum = 0;
                // An array's enumerator and a list's in one local, in either order, and empty ones.
                int[] array = [4, 1, 7], none = [];
                List<int> list = [2, 9, 3], empty = [];
                foreach (var number in array.Concat(list)) sum = unchecked(sum * 7 + number);
                foreach (var number in list.Concat(array)) sum = unchecked(sum * 7 - number);
                foreach (var number in none.Concat(list)) sum = unchecked(sum * 5 + number);
                foreach (var number in array.Concat(empty)) sum = unchecked(sum * 5 - number);
                foreach (var number in array.Concat(array)) sum = unchecked(sum * 3 + number);
                return sum;
            }

            private static int Case69()
            {
                var sum = 0;
                // Left early in the first and in the second, and by an exception.
                int[] array = [4, 1, 7];
                List<int> list = [2, 9, 3];
                for (var ends = 0; ends < 10; ends++)
                {
                    foreach (var number in array.Concat(list)) { if (number == ends) break; sum = unchecked(sum * 7 + number); }
                    try { foreach (var number in array.Concat(list)) sum = unchecked(sum * 7 + 100 / (number - ends)); }
                    catch (DivideByZeroException) { sum++; }
                }
                return sum;
            }

            private static int Case70()
            {
                var sum = 0;
                // The iterator in the middle is told that it is over, whichever loop is left.
                int[] array = [4, 1, 7];
                for (var ends = 0; ends < 9; ends++)
                {
                    foreach (var item in array.Select(number => new Item { Value = number }).Concat(Items()).Concat(array.Select(number => new Item { Value = number + 1 })))
                    {
                        if (item.Value == ends) break;
                        sum = unchecked(sum * 5 + item.Value);
                    }
                }
                return sum;
            }

            private static int Case71()
            {
                var sum = 0;
                // By hand, with the array's read again where the list's has taken its place.
                IEnumerable<int> array = new[] { 4, 1, 7 }, list = new List<int> { 2, 9, 3 };
                IEnumerator<int> held = array.GetEnumerator();
                var first = held;
                try
                {
                    while (held.MoveNext()) sum = unchecked(sum * 7 + held.Current);
                    held.Dispose();
                    held = list.GetEnumerator();
                    while (held.MoveNext()) sum = unchecked(sum * 7 + held.Current);
                    first.Reset();
                    if (first.MoveNext()) sum = unchecked(sum * 7 + first.Current);
                }
                finally { if (held != null) held.Dispose(); }
                return sum;
            }

            private static int Case72()
            {
                var sum = 0;
                // Collections the method is given: a list, a class made from one, and none.
                int[] array = [4, 1, 7];
                List<int> list = [2, 9, 3];
                for (var ends = 0; ends < 10; ends++)
                {
                    sum = unchecked(sum * 7 + Joined(array, list, ends) + Paired(list, list, ends));
                    sum = unchecked(sum * 7 + Joined(array, new Numbers { 5, 0, 6 }, ends) + Paired(new Numbers { 5, 6 }, list, ends));
                }
                try { sum += Joined(array, null, 1); } catch (ArgumentNullException) { sum = unchecked(sum * 3 + 1); }
                try { sum += Joined(null, list, 1); } catch (ArgumentNullException) { sum = unchecked(sum * 3 + 2); }
                try { sum += Paired(list, null, 1); } catch (ArgumentNullException) { sum = unchecked(sum * 3 + 1); }
                return sum;
            }

            private static int Case73()
            {
                // Arguments that were tested and then given something else, before the second test and in a loop.
                return unchecked(Replaced("a", null) * 100 + Replaced("ab", "c") * 10 + Replaced(null, "abc") + Shortened("abcd") * 1000);
            }

            private static int Case74()
            {
                // Given something else in a finally, and in a handler, that run on the way to the second test.
                return unchecked(InFinally("a", true) * 100 + InFinally("ab", false) * 10 + InHandler("abc", 0) + InHandler("abcd", 1) * 1000);
            }

            private static int Case75()
            {
                var sum = 0;
                // Searches of a list at every length and place, whose array is longer than it, with a match only behind its end.
                for (var length = 0; length < 14; length++)
                {
                    var list = new List<int>(20);
                    for (var place = 0; place < 14; place++) list.Add(place * 3);
                    list.RemoveRange(length, list.Count - length);
                    for (var place = 0; place < 14; place++)
                    {
                        var sought = place * 3;
                        if (list.Any(number => number == sought)) sum++;
                        if (list.Where(number => number > 4).Any(number => number == sought)) sum = unchecked(sum * 3 + 1);
                        sum = unchecked(sum * 5 + list.Where(number => number > sought).FirstOrDefault(number => (number & 1) != 0));
                        if (list.All(number => number != sought)) sum = unchecked(sum * 3 + 2);
                        sum = unchecked(sum * 7 + list.Where(number => number > sought).Count(number => number < 30));
                        foreach (var number in list.Where(number => number >= sought)) sum = unchecked(sum + number);
                    }
                    try { if (list.Any(number => 100 / (number - 9) == 7)) sum++; } catch (DivideByZeroException) { sum = unchecked(sum * 3 + 1); }
                }
                return sum;
            }

            private static int Case76()
            {
                var sum = 0;
                // An iterator over a list, read here, whose loop stands in the block that gives the list's enumerator back.
                foreach (var number in OddOf(new List<int> { 5, 2, 3, 8, 1 })) sum = sum * 10 + number;
                foreach (var number in OddOf(new Numbers { 3, 4, 7 })) sum = sum * 10 + number;
                foreach (var number in OddOf([])) sum = sum * 10 + number;
                if (OddOf(new List<int> { 2, 3 }).Any(static number => number == 3)) sum++;
                return sum;
            }

            private static int CaseLast()
            {
                var sum = 0;
                foreach (var number in new[] { 5, 1, 7, 2 }.SkipWhile(static number => number != 1)) sum = sum * 10 + number;
                foreach (var number in Enumerable.Range(0, 9).SkipWhile(static number => number < 7)) sum = sum * 10 + number;
                return sum;
            }

            private sealed class Numbers : List<int>;

            private static IEnumerable<int> OddOf(IEnumerable<int> source)
            {
                foreach (var number in source) if ((number & 1) != 0) yield return number;
            }

            private static int Joined(int[] array, List<int> list, int ends)
            {
                var sum = 0;
                foreach (var number in array.Concat(list)) { if (number == ends) break; sum = unchecked(sum * 7 + number); }
                return sum;
            }

            private static int Paired(List<int> left, List<int> right, int ends)
            {
                var sum = 0;
                foreach (var (one, other) in left.Zip(right)) { if (one == ends) break; sum = unchecked(sum * 7 + one - other); }
                return sum;
            }

            private static int Replaced(string text, string other)
            {
                if (text == null) return 7;
                var length = text.Length;
                text = other;
                return text == null ? length : length + text.Length;
            }

            private static int Shortened(string text)
            {
                var turns = 0;
                while (text != null)
                {
                    turns += text.Length;
                    text = text.Length > 1 ? text.Substring(1) : null;
                }
                return text == null ? turns : -1;
            }

            private static int InFinally(string text, bool drops)
            {
                if (text == null) return 7;
                try { if (text.Length > 5) return 8; }
                finally { if (drops) text = null; }
                return text == null ? 3 : text.Length;
            }

            private static int InHandler(string text, int divisor)
            {
                if (text == null) return 7;
                var sum = 0;
                try { sum = text.Length / divisor; }
                catch (DivideByZeroException) { text = null; }
                return text == null ? 5 : sum;
            }
        }
        """;
}
