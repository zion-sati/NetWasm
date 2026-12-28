// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Constructors that take an iterator, as `new List<int>(Odd(values))` does, against desktop .NET. The constructor's code can run
// in the method that makes the object, so each case is something that would tell: a field read before it is stored, one another
// class or another constructor always sets, a base constructor that calls the derived class, a constructor that keeps the
// iterator, hands the object on or throws halfway, the class's initializer, the order of the arguments' effects, and a struct.
public sealed class IteratorConstructorCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ConstructorsThatTakeAnIteratorMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("IteratorConstructors" + optimization, "NetWasm.Correctness.IteratorConstructors", Source, [.. Enumerable.Range(0, 28)])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    // The iterator is gone where the constructor does nothing with it but run it: the method neither makes one nor calls the
    // iterator method that does. A second iterator inside the first stays at Oz, where both together are too much code.
    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AnIteratorAConstructorOnlyRunsIsNotMade(FinalWasmOptimization optimization)
    {
        string[] small =
        [
            "BaseField", "EitherOne", "FromBase", "InALoop", "Initializers", "IteratorThrows", "NewList", "NewListOfTwo", "NewSet", "StopsEarly",
            "ToList", "TwoConstructors", "WithItemsOnTheStack",
        ];
        string[] running = optimization == FinalWasmOptimization.Oz ? small : [.. small, "OtherCollections"];
        using var assets = TestAssets.Create();
        var result = NetWasmCompiler.Compile(new CompilerOptions(assets.CompileOptimizedSource("IteratorConstructors" + optimization, Source),
            [.. assets.Framework], "NetWasm.Correctness.IteratorConstructors.EntryPoint", "Run", [], Optimization: optimization));

        var bodies = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Where(static body => body.Method.DeclaringType.FullName == "NetWasm.Correctness.IteratorConstructors.EntryPoint").ToArray();
        string[] all =
        [
            "BaseField", "EitherOne", "FromBase", "HandsItOn", "InALoop", "InAStruct", "InATry", "Initializers", "IteratorThrows", "KeepsIt",
            "NewList", "NewListOfTwo", "NewSet", "OfStrings", "Order", "OtherCollections", "StopsEarly", "TheSameTwice", "ThrowsHalfway",
            "ToList", "TwoArguments", "TwoConstructors", "WithItemsOnTheStack",
        ];
        var missing = all.Except(bodies.Select(static body => body.Method.Definition.Name)).ToArray();
        Assert.True(missing.Length == 0, "not in the program: " + string.Join(", ", missing));
        var actual = string.Join(", ", bodies.Where(static body => !body.Body.Instructions.Any(MakesAnIterator))
            .Select(static body => body.Method.Definition.Name).Intersect(all).Order(StringComparer.Ordinal));
        Assert.True(string.Join(", ", running.Order(StringComparer.Ordinal)) == actual, "without an iterator: " + actual);
    }

    private static bool MakesAnIterator(CilInstruction instruction) =>
        instruction.Operand is CilOperand.MethodInstance { Value: var called } &&
        (instruction.Operation == CilOperation.NewObject && called.DeclaringType.FullName is { } made && made.Contains(">d__", StringComparison.Ordinal) ||
            called.Definition.Name is "Above" or "Odd" or "Pairs" or "Texts" or "Throws" or "Traced" or "Tripled");

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.IteratorConstructors;

        // A base class whose field one derived class sets and another never does.
        public abstract class Named
        {
            protected string Name;
            public int NameLength { [MethodImpl(MethodImplOptions.NoInlining)] get => Name == null ? -1 : Name.Length; }
        }

        public sealed class WithName : Named
        {
            public WithName(string name) => Name = name;
        }

        public sealed class WithoutName : Named
        {
            public int Sum;

            public WithoutName(IEnumerable<int> values)
            {
                foreach (var value in values) Sum += value;
            }
        }

        // Two constructors: one sets the array, the other leaves it.
        public sealed class Slots
        {
            private int[] _slots;
            public int Sum;

            public Slots(int count) => _slots = new int[count];

            public Slots(IEnumerable<int> values)
            {
                foreach (var value in values) Sum += value;
            }

            public int Count { [MethodImpl(MethodImplOptions.NoInlining)] get => _slots == null ? -1 : _slots.Length; }
        }

        // Reads its fields before it stores them.
        public sealed class ReadsFirst
        {
            private readonly int[] _items;
            private readonly int _seen;
            public readonly int Before;

            public ReadsFirst(IEnumerable<int> values)
            {
                Before = (_items == null ? 1 : 0) + (_seen == 0 ? 10 : 0);
                _items = new int[3];
                foreach (var value in values)
                {
                    Before = Before * 31 + _seen;
                    _seen += value;
                    _items[_seen & 1]++;
                }
            }

            public int Hash => (Before * 31 + _seen) * 31 + _items[0] * 100 + _items[1];
        }

        // The base constructor calls a method of the derived class, which finds the fields its initializers set and no others.
        public abstract class Calls
        {
            public int Found;
            protected Calls() => Found = Look();
            protected Calls(IEnumerable<int> values) { foreach (var value in values) Found = Found * 3 + Look() + value; }
            protected abstract int Look();
        }

        public sealed class Called : Calls
        {
            private readonly string _early = "early";
            private readonly string _late;
            public Called(IEnumerable<int> values) : base(values) => _late = "late";
            public Called() => _late = "never read";
            protected override int Look() => (_early == null ? 0 : _early.Length) + (_late == null ? 100 : _late.Length);
            public int Again() => Look();
        }

        public sealed class Keeps(IEnumerable<int> values)
        {
            public readonly IEnumerable<int> Values = values;
        }

        public sealed class Registers
        {
            public static readonly List<object> Seen = [];
            public static Registers Last;
            public int Sum;

            public Registers(IEnumerable<int> values, bool hand)
            {
                Last = this;
                if (hand) Seen.Add(values);
                foreach (var value in values)
                {
                    if (value == 13) throw new InvalidOperationException("13");
                    Sum += value;
                }
                Sum += 1000;
            }
        }

        public sealed class Started
        {
            public static readonly int Order = EntryPoint.Mark("static");
            static Started() => EntryPoint.Mark("cctor");
            public int Sum;
            public Started(IEnumerable<int> values) { foreach (var value in values) Sum += value; EntryPoint.Mark("made"); }
        }

        public class Chained
        {
            private readonly int _factor = EntryPoint.Mark("factor");
            public int Sum;
            public Chained(IEnumerable<int> values) : this(values, 3) => Sum++;
            protected Chained(IEnumerable<int> values, int by) { foreach (var value in values) Sum += value * by + (_factor & 1); }
        }

        public sealed class Derived : Chained
        {
            private readonly int _own = EntryPoint.Mark("own");
            public Derived(IEnumerable<int> values) : base(values, 5) => Sum = Sum * 7 + (_own & 3);
        }

        public readonly struct Total
        {
            public readonly long Sum;
            public Total(IEnumerable<int> values) { foreach (var value in values) Sum += value; }
        }

        public sealed class Both<T>
        {
            public readonly List<T> Left = [];
            public readonly List<T> Right = [];
            public Both(IEnumerable<T> left, int between, IEnumerable<T> right)
            {
                foreach (var value in left) Left.Add(value);
                EntryPoint.Mark("between" + between);
                foreach (var value in right) Right.Add(value);
            }
        }

        public sealed class Finalized
        {
            public int Sum;
            public Finalized(IEnumerable<int> values) { foreach (var value in values) Sum += value; }
            ~Finalized() => Sum = -1;
        }

        public static class EntryPoint
        {
            private static readonly int[] s_values = [5, 2, 9, 13, 4, 7, 7, 1, 0, 21, 8, 3, 30, 11];
            private static int s_trace;

            public static int Mark(string what)
            {
                foreach (var c in what) s_trace = s_trace * 31 + c;
                return s_trace;
            }

            public static int Trace() => 0;

            public static int Run(int input)
            {
                s_trace = 17;
                Registers.Last = null;
                Registers.Seen.Clear();
                int result;
                try
                {
                    result = Case(input);
                }
                catch (Exception exception)
                {
                    result = exception switch { ArgumentNullException => -2, NullReferenceException => -3, _ => -4 };
                }
                return Mix(result, s_trace);
            }

            private static int Case(int input) => input switch
            {
                0 => Of(ToList(s_values)),
                1 => Of(NewList(s_values)),
                2 => Of(NewListOfTwo(s_values)),
                3 => NewSet(s_values),
                4 => BaseField(s_values),
                5 => TwoConstructors(s_values),
                6 => new ReadsFirst(Odd(s_values)).Hash,
                7 => FromBase(s_values),
                8 => KeepsIt(s_values),
                9 => HandsItOn(s_values),
                10 => ThrowsHalfway(s_values),
                11 => Order(s_values),
                12 => Initializers(s_values),
                13 => IteratorThrows(s_values),
                14 => NewList(null).Count,
                15 => new List<int>((IEnumerable<int>)null).Count,
                16 => InALoop(s_values),
                17 => InAStruct(s_values),
                18 => TwoArguments(s_values),
                19 => TheSameTwice(s_values),
                20 => OfStrings(s_values),
                21 => OtherCollections(s_values),
                22 => new Finalized(Odd(s_values)).Sum,
                23 => EitherOne(s_values, true) * 31 + EitherOne(s_values, false),
                24 => InATry(s_values),
                25 => Of(NewList([])),
                26 => WithItemsOnTheStack(s_values),
                27 => StopsEarly(s_values),
                _ => 0,
            };

            [MethodImpl(MethodImplOptions.NoInlining)] private static List<int> ToList(int[] values) => Odd(values).ToList();
            [MethodImpl(MethodImplOptions.NoInlining)] private static List<int> NewList(int[] values) => new(Odd(values));
            [MethodImpl(MethodImplOptions.NoInlining)] private static List<int> NewListOfTwo(int[] values) => new(Tripled(Odd(values)));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NewSet(int[] values)
            {
                var set = new HashSet<int>(Odd(values));
                return Mix(set.Count, (set.Contains(7) ? 1 : 0) + (set.Contains(2) ? 2 : 0));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int BaseField(int[] values)
            {
                Named named = new WithName("name"), unnamed = new WithoutName(Odd(values));
                return Mix(named.NameLength, unnamed.NameLength);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TwoConstructors(int[] values)
            {
                var (made, left) = (new Slots(4), new Slots(Odd(values)));
                return Mix(Mix(made.Count, left.Count), left.Sum);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FromBase(int[] values)
            {
                var called = new Called(Odd(values));
                return Mix(Mix(called.Found, called.Again()), new Called().Found);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int KeepsIt(int[] values)
            {
                var keeps = new Keeps(Odd(values));
                return Mix(keeps.Values.Sum(), keeps.Values.Count());
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int HandsItOn(int[] values)
            {
                var made = new Registers(Odd(values.Where(value => value != 13).ToArray()), true);
                return Mix(made.Sum, ((IEnumerable<int>)Registers.Seen[0]).Sum() + (ReferenceEquals(made, Registers.Last) ? 1 : 0));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int ThrowsHalfway(int[] values)
            {
                Registers made = null;
                try
                {
                    made = new Registers(Odd(values), false);
                }
                catch (InvalidOperationException)
                {
                    return Mix(made == null ? 1 : 0, Registers.Last.Sum);
                }
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Order(int[] values) => new Started(Traced(values)).Sum;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Initializers(int[] values) => Mix(new Chained(Traced(values)).Sum, new Derived(Traced(values)).Sum);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int IteratorThrows(int[] values)
            {
                try
                {
                    return new List<int>(Throws(values)).Count;
                }
                catch (DivideByZeroException)
                {
                    return Mark("caught");
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InALoop(int[] values)
            {
                List<int> last = null;
                var hash = 0;
                for (var i = 0; i < 5; i++)
                {
                    var list = new List<int>(Above(values, i * 3));
                    hash = Mix(hash, Of(list) + (ReferenceEquals(last, list) ? 1 : 0) + (last?.Count ?? -1));
                    last = list;
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)] private static int InAStruct(int[] values) => (int)new Total(Odd(values)).Sum;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TwoArguments(int[] values)
            {
                var both = new Both<int>(Traced(values), Mark("argument"), Tripled(Traced(values)));
                return Mix(Of(both.Left), Of(both.Right));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int TheSameTwice(int[] values)
            {
                var odd = Odd(values);
                var both = new Both<int>(odd, 1, odd);
                return Mix(Of(both.Left), Of(both.Right));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OfStrings(int[] values)
            {
                var hash = 0;
                foreach (var text in new List<string>(Texts(values))) hash = Mix(hash, text?.Length ?? -1);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int OtherCollections(int[] values)
            {
                var (queue, stack) = (new Queue<int>(Odd(values)), new Stack<int>(Odd(values)));
                var (linked, sorted) = (new LinkedList<int>(Odd(values)), new SortedSet<int>(Odd(values)));
                var map = new Dictionary<int, string>(Pairs(values));
                return Mix(Mix(Mix(queue.Dequeue(), stack.Pop()), Mix(linked.Last.Value, sorted.Max)), Mix(map.Count, map[30].Length));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int EitherOne(int[] values, bool odd) => Of(new List<int>(odd ? Odd(values) : Above(values, 6)));

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int InATry(int[] values)
            {
                List<int> list = null;
                try
                {
                    list = new List<int>(Throws(values));
                }
                catch (DivideByZeroException)
                {
                    list = new List<int>(Odd(values));
                }
                finally
                {
                    Mark(list == null ? "none" : "one");
                }
                return Of(list);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int WithItemsOnTheStack(int[] values) =>
                Mix(Mark("first") & 7, new List<int>(Traced(values)).Count * Mark("second") + new List<int>(Odd(values)).Count);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int StopsEarly(int[] values)
            {
                foreach (var value in new List<int>(Traced(values))) if (value > 8) return value;
                return -1;
            }

            private static IEnumerable<int> Odd(int[] values)
            {
                foreach (var value in values) if ((value & 1) != 0) yield return value;
            }

            private static IEnumerable<int> Above(int[] values, int limit)
            {
                foreach (var value in values) if (value > limit) yield return value;
            }

            private static IEnumerable<int> Tripled(IEnumerable<int> values)
            {
                foreach (var value in values) yield return value * 3;
            }

            private static IEnumerable<int> Traced(int[] values)
            {
                Mark("start");
                foreach (var value in values)
                {
                    Mark("v" + value);
                    if (value != 4) yield return value;
                }
                Mark("end");
            }

            private static IEnumerable<int> Throws(int[] values)
            {
                try
                {
                    foreach (var value in values) yield return 100 / (value - 4);
                }
                finally
                {
                    Mark("disposed");
                }
            }

            private static IEnumerable<string> Texts(int[] values)
            {
                foreach (var value in values) yield return value > 20 ? null : new string('x', value);
            }

            private static IEnumerable<KeyValuePair<int, string>> Pairs(int[] values)
            {
                for (var i = 0; i < values.Length; i++) if (i != 5) yield return new(values[i], "at" + i);
            }

            private static int Of(List<int> list)
            {
                var hash = list.Count;
                foreach (var value in list) hash = Mix(hash, value);
                return hash;
            }

            private static int Mix(int hash, int value) => unchecked(hash * 31 + value);
        }
        """;
}
