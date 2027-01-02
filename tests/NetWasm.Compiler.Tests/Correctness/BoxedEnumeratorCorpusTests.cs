// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

using static CompilerTestSupport;

// Collections read as an IEnumerable<T>, whose GetEnumerator gives a boxed struct, against desktop .NET: a list the method
// makes, one a method is called with, the framework's other collections, a class that extends List and one with a struct
// enumerator of the program's own. Lists are empty, changed in the loop, left early, and read by lambdas that throw. And
// boxes a called method makes as another interface or an object: changed through it, copied out of it, kept and locked.
public sealed class BoxedEnumeratorCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void CollectionsReadThroughTheInterfaceMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("BoxedEnumerator", "NetWasm.Correctness.BoxedEnumerator", Source, [.. Enumerable.Range(0, Shapes * 5)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        });

    // The enumerator of a list the method makes is in its locals, not in a box.
    [Fact]
    public void AListTheMethodMakesIsReadWithoutABox()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("BoxedEnumerator", Source);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [.. assets.Framework], "NetWasm.Correctness.BoxedEnumerator.EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: FinalWasmOptimization.O3)
        {
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        });

        // A copy that knows its list's class is among the constructed methods.
        var methods = compilation.Program.Methods.Values.Concat(compilation.Program.ConstructedMethods.Values).ToLookup(static method => method.Method.Definition.Name);

        Assert.All(["MadeHere", "MadeAndLeftEarly"], name =>
        {
            Assert.NotEmpty(methods[name]);
            Assert.All(methods[name], static method => Assert.DoesNotContain(method.Body.Instructions, static instruction =>
                instruction.Operation == CilOperation.Box ||
                instruction is { Operation: CilOperation.CallVirtual, Operand: CilOperand.MethodInstance { Value.Definition.Name: "GetEnumerator" or "MoveNext" } }));
        });
    }

    private const int Shapes = 30;

    private const string Source = """
        #nullable disable
        using System;
        using System.Collections;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;
        using System.Text;

        namespace NetWasm.Correctness.BoxedEnumerator;

        public sealed class RefusedException(string message) : Exception(message);

        // Its own enumerator behind the interface, List's behind the class.
        public sealed class Doubled : List<int>, IEnumerable<int>
        {
            IEnumerator<int> IEnumerable<int>.GetEnumerator()
            {
                for (var index = 0; index < Count; index++) yield return this[index] * 2;
            }
        }

        public class Plain : List<int>;

        // A struct enumerator that logs its Dispose.
        public sealed class Steps(int count) : IEnumerable<int>
        {
            public struct Enumerator(int count) : IEnumerator<int>
            {
                private int _at;

                public readonly int Current => _at * 3;

                readonly object IEnumerator.Current => Current;

                public bool MoveNext() => _at < count && ++_at <= count;

                public void Reset() => _at = 0;

                public readonly void Dispose() => EntryPoint.Log.Append('d').Append(_at);
            }

            public Enumerator GetEnumerator() => new(count);

            IEnumerator<int> IEnumerable<int>.GetEnumerator() => GetEnumerator();

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        public interface IStep
        {
            int At { get; }

            void Add(int by);

            IStep Next();
        }

        public struct Counter : IStep
        {
            public int Number;
            public string Text;

            public readonly int At => Number + (Text == null ? 0 : Text.Length * 100);

            public void Add(int by) => Number += by;

            // A box of its own each time.
            public IStep Next()
            {
                Number++;
                return this;
            }
        }

        public class Maker(int seed)
        {
            protected int Seed { get; } = seed;

            public virtual IStep Make() => new Counter { Number = Seed };

            public virtual object Boxed(int kind) => kind > 2 ? kind : kind == 2 ? "two" : null;

            public object Maybe(int? number) => number;
        }

        public sealed class TextMaker(int seed) : Maker(seed)
        {
            public override IStep Make() => new Counter { Number = Seed * 10, Text = "ab" };

            public override object Boxed(int kind) => (long)kind;
        }

        // Every loop over it goes on with the one enumerator.
        public sealed class OneReader(List<int> list) : IEnumerable<int>
        {
            private IEnumerator<int> _items;

            public IEnumerator<int> GetEnumerator() => _items ??= list.GetEnumerator();

            IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        }

        public static class EntryPoint
        {
            private static object s_kept;

            public static readonly StringBuilder Log = new();

            private static readonly int[] s_counts = [0, 1, 2, 7, 40];

            public static int Trace() => 0;

            public static int Run(int input)
            {
                Log.Clear();
                var count = s_counts[input % 5];
                string result;
                try
                {
                    result = Shape(input / 5, count);
                }
                catch (Exception exception)
                {
                    result = exception switch
                    {
                        RefusedException => "refused " + exception.Message,
                        InvalidOperationException => "changed",
                        NullReferenceException => "null",
                        _ => "other",
                    };
                }

                var hash = 17;
                foreach (var letter in result + "|" + Log) hash = unchecked(hash * 31 + letter);
                return hash;
            }

            private static string Shape(int shape, int count) => shape switch
            {
                0 => MadeHere(Numbers(count)),
                1 => MadeAndLeftEarly(Numbers(count), 9),
                2 => MadeAndChanged(count),
                3 => MadeAndThrows(count),
                4 => MadeAndFiltered(Numbers(count)),
                5 => Odd(new List<int>(Numbers(count)), 1) + "," + Odd(new List<int>(), 2),
                6 => Odd(null, 3),
                7 => Extended(count),
                8 => Odd(new Doubled { 1, 2, count }, 4) + "," + Odd(new Plain { 3, count }, 5),
                9 => OwnStruct(count),
                10 => Odd(new Steps(count), 6),
                11 => Others(Numbers(count)),
                12 => Pairs(Numbers(count)),
                13 => MadeInALoop(count),
                14 => MadeOnTwoPaths(count),
                15 => ReadTwice(Numbers(count)),
                16 => ThrowsAheadOfTheCall(count),
                17 => PassedOn(Numbers(count)),
                18 => ByHand(Numbers(count)),
                19 => Nested(Numbers(count)),
                20 => TwoNames(count),
                21 => Kept(count),
                22 => OneOfFour(count),
                23 => LastOfALoop(count),
                24 => ChangedInItsBox(count),
                25 => OfANullable(count),
                26 => LockedOn(count),
                27 => ReadOnAfterABreak(count),
                28 => TwoAtOnce(count),
                _ => TextsInTexts(count),
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int[] Numbers(int count)
            {
                var numbers = new int[count];
                for (var index = 0; index < count; index++) numbers[index] = index * 7 % 11;
                return numbers;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MadeHere(int[] numbers)
            {
                IEnumerable<int> list = new List<int>(numbers);
                var sum = 0L;
                foreach (var number in list)
                {
                    if ((number & 1) != 0) sum = sum * 3 + number;
                }

                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MadeAndLeftEarly(int[] numbers, int last)
            {
                IEnumerable<int> list = new List<int>(numbers);
                var sum = 0;
                foreach (var number in list)
                {
                    if (number == last) return "left " + sum;
                    sum += number;
                }

                return "all " + sum;
            }

            // The list says so at the element after the one it is changed at.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MadeAndChanged(int count)
            {
                var list = new List<int>(Numbers(count));
                IEnumerable<int> source = list;
                foreach (var number in source)
                {
                    Log.Append(number).Append(',');
                    if (number == 3) list.Add(number);
                }

                return "all";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MadeAndThrows(int count)
            {
                IEnumerable<int> list = new List<int>(Numbers(count));
                var sum = 0;
                try
                {
                    foreach (var number in list)
                    {
                        sum += number;
                        if (number == 10) throw new RefusedException("at " + sum);
                    }
                }
                catch (RefusedException refused)
                {
                    return refused.Message;
                }

                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MadeAndFiltered(int[] numbers)
            {
                var limit = numbers.Length / 2;
                IEnumerable<int> list = new List<int>(numbers);
                return list.Where(number => number > limit).Select(number => number + limit).Sum() + "," + list.Count(number => number < limit) + "," +
                    list.Any(number => number == limit);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Odd(IEnumerable<int> source, int salt)
            {
                var sum = salt;
                foreach (var number in source)
                {
                    if ((number & 1) != 0) sum = unchecked(sum * 5 + number);
                }

                return sum + "";
            }

            // The class's own enumerator, not List's.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Extended(int count)
            {
                IEnumerable<int> doubled = new Doubled { 1, count, 3 };
                List<int> held = new Doubled { 4, count };
                IEnumerable<int> plain = new Plain { 5, count };
                var sum = 0;
                foreach (var number in doubled) sum = sum * 3 + number;
                foreach (var number in (IEnumerable<int>)held) sum = sum * 3 + number;
                foreach (var number in held) sum = sum * 3 + number;
                foreach (var number in plain) sum = sum * 3 + number;
                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OwnStruct(int count)
            {
                IEnumerable<int> steps = new Steps(count);
                var sum = 0;
                foreach (var number in steps)
                {
                    if (number == 15) break;
                    sum += number;
                }

                foreach (var number in steps)
                {
                    if (number == 18) throw new RefusedException("steps " + sum);
                    sum += number;
                }

                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Others(int[] numbers)
            {
                IEnumerable<int> set = new HashSet<int>(numbers);
                IEnumerable<int> queue = new Queue<int>(numbers);
                IEnumerable<int> stack = new Stack<int>(numbers);
                IEnumerable<int> linked = new LinkedList<int>(numbers);
                IEnumerable<int> sorted = new SortedSet<int>(numbers);
                var sum = 0;
                foreach (var number in set) sum = unchecked(sum * 3 + number);
                foreach (var number in queue) sum = unchecked(sum * 3 + number);
                foreach (var number in stack) sum = unchecked(sum * 3 + number);
                foreach (var number in linked) sum = unchecked(sum * 3 + number);
                foreach (var number in sorted) sum = unchecked(sum * 3 + number);
                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Pairs(int[] numbers)
            {
                var map = new Dictionary<int, string>();
                foreach (var number in numbers) map[number] = "n" + number;
                IEnumerable<KeyValuePair<int, string>> pairs = map;
                IEnumerable<string> values = map.Values;
                var text = "";
                foreach (var pair in pairs) text += pair.Key + pair.Value;
                foreach (var value in values) text += value;
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MadeInALoop(int count)
            {
                var sum = 0;
                for (var round = 0; round < 3; round++)
                {
                    IEnumerable<int> list = new List<int> { round, count };
                    foreach (var number in list) sum = sum * 3 + number;
                }

                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string MadeOnTwoPaths(int count)
            {
                IEnumerable<int> source = count > 2 ? new List<int>(Numbers(count)) : count == 1 ? new Steps(4) : new HashSet<int> { 5, count };
                var sum = 0;
                foreach (var number in source) sum = unchecked(sum * 3 + number);
                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ReadTwice(int[] numbers)
            {
                var list = new List<int>(numbers);
                IEnumerable<int> source = list;
                var sum = 0;
                foreach (var number in source) sum += number;
                list.Clear();
                foreach (var number in source) sum = -number;
                list.Add(8);
                foreach (var number in source) sum = sum * 3 + number;
                return sum + "";
            }

            private static int Refuse(int count) => count > 1 ? throw new RefusedException("ahead " + count) : count;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ThrowsAheadOfTheCall(int count) =>
                Read(Logged(new List<int> { 1, count }), Refuse(count));

            private static IEnumerable<int> Logged(List<int> list)
            {
                Log.Append("list,");
                return list;
            }

            private static string Read(IEnumerable<int> source, int first)
            {
                Log.Append("read,");
                foreach (var number in source) first = first * 3 + number;
                return first + "";
            }

            // The enumerator goes to a method as an interface, and is read on afterwards.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string PassedOn(int[] numbers)
            {
                IEnumerable<int> list = new List<int>(numbers);
                using var items = list.GetEnumerator();
                var first = Next(items);
                var second = items.MoveNext() ? items.Current : -2;
                return first + "," + second + "," + Next(items);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Next(IEnumerator<int> items) => items.MoveNext() ? items.Current : -1;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ByHand(int[] numbers)
            {
                IEnumerable list = new List<int>(numbers);
                var items = list.GetEnumerator();
                var text = "";
                while (items.MoveNext()) text += items.Current;
                items.Reset();
                return text + items.MoveNext();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Nested(int[] numbers)
            {
                IEnumerable<int> outer = new List<int>(numbers);
                IEnumerable<int> inner = new List<int> { 1, numbers.Length };
                var sum = 0;
                foreach (var one in outer)
                {
                    foreach (var two in inner) sum = unchecked(sum * 3 + one * two);
                }

                return sum + "";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TwoNames(int count)
            {
                var first = new Maker(count).Make();
                var same = first;
                first.Add(3);
                var next = same.Next();
                next.Add(10);
                return first.At + "," + same.At + "," + next.At + ReferenceEquals(first, same) + ReferenceEquals(first, next);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Kept(int count)
            {
                Maker maker = new TextMaker(count);
                var made = maker.Make();
                s_kept = made;
                made.Add(1);
                ((IStep)s_kept).Add(2);
                return made.At + "," + ((IStep)s_kept).At + ReferenceEquals(made, s_kept);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OneOfFour(int count)
            {
                var maker = count > 2 ? new Maker(count) : new TextMaker(count);
                var made = maker.Make();
                made.Add(1);
                var boxed = maker.Boxed(count);
                var other = new Maker(count).Boxed(count);
                return made.At + "," + (boxed ?? "none") + (boxed is int) + (boxed is long) + "," + (other ?? "none") + (other is int) + (other is string);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string LastOfALoop(int count)
            {
                var maker = new Maker(count);
                IStep last = null;
                var sum = 0;
                for (var index = 0; index < count; index++)
                {
                    var made = maker.Make();
                    made.Add(index);
                    if (last != null) sum = unchecked(sum * 3 + last.At);
                    last = (index & 1) == 0 ? made : made.Next();
                }

                return sum + "," + last?.At;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ChangedInItsBox(int count)
            {
                var maker = new Maker(count);
                var made = maker.Make();
                var copy = (Counter)made;
                copy.Number += 100;
                made.Add(1);
                Unsafe.Unbox<Counter>(made).Number += 5;
                var text = copy.At + "," + made.At;
                try
                {
                    return text + "," + (int)maker.Boxed(count);
                }
                catch (InvalidCastException)
                {
                    return text + ",cast";
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string OfANullable(int count)
            {
                var maker = new Maker(count);
                var some = maker.Maybe(count > 2 ? count : null);
                var number = maker.Maybe(count);
                return (some == null) + "," + (number is int) + (some ?? "none") + Equals(some, number);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string LockedOn(int count)
            {
                object made = new Maker(count).Make();
                lock (made) ((IStep)made).Add(4);
                s_kept = made;
                return made.Equals(new Counter { Number = count + 4 }) + "," + ((IStep)s_kept).At;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string ReadOnAfterABreak(int count)
            {
                IEnumerable<int> reader = new OneReader([.. Numbers(count)]);
                var text = "";
                foreach (var number in reader)
                {
                    text += number + ",";
                    if (number == 7) break;
                }

                foreach (var number in reader) text += number + ";";
                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TwoAtOnce(int count)
            {
                IEnumerable<int> list = new List<int>(Numbers(count));
                using var slow = list.GetEnumerator();
                using var fast = list.GetEnumerator();
                var sum = 0;
                while (slow.MoveNext())
                {
                    if (fast.MoveNext()) fast.MoveNext();
                    sum = unchecked(sum * 3 + slow.Current * 10 + fast.Current);
                }

                return sum + "";
            }

            // The strings are new, and one is made in each round of the outer loop.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string TextsInTexts(int count)
            {
                IEnumerable<string> texts = new List<string>(Enumerable.Range(0, count).Select(static number => "t" + number));
                var text = "";
                foreach (var outer in texts)
                {
                    text += outer;
                    foreach (var inner in texts) text += inner[1];
                }

                return text;
            }
        }
        """;
}
