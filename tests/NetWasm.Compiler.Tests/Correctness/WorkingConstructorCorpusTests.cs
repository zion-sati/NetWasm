// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

using static CompilerTestSupport;

// Objects a method keeps to itself whose constructors do more than fill them, against desktop .NET: they check arguments,
// choose defaults, read what they stored, call other constructors and methods, loop, and throw at any of these points, where
// what ran before must have run and an object made earlier stays what it was. Others let the object go or are entered by a
// class's initializer or a finalizer.
public sealed class WorkingConstructorCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O2)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ObjectsWhoseConstructorsWorkMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("WorkingConstructor", "NetWasm.Correctness.WorkingConstructor", Source, [.. Enumerable.Range(0, Shapes)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            FeatureSwitches = Switches,
        });

    // The object is gone, and with it for First over a sorted query the sort.
    [Fact]
    public void SuchAnObjectIsNotMade()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("WorkingConstructor", Source);
        var compilation = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [.. assets.Framework], "NetWasm.Correctness.WorkingConstructor.EntryPoint", "Run", [],
            Target: WasmTarget.Wasm32, Optimization: FinalWasmOptimization.O3)
        {
            FeatureSwitches = Switches,
        });
        var methods = compilation.Program.Methods.Values.Concat(compilation.Program.ConstructedMethods.Values).ToLookup(static method => method.Method.Definition.Name);

        Assert.All(["Checked", "Defaulted", "Chained", "SmallestKey", "SortedInts", "EachOnce"], name =>
        {
            Assert.NotEmpty(methods[name]);
            Assert.DoesNotContain(methods[name].SelectMany(static method => method.Body.Instructions), static instruction =>
                instruction is { Operation: CilOperation.NewObject, Operand: CilOperand.MethodInstance { Value.DeclaringType: var type } } &&
                !type.CanonicalName.Contains("Exception", StringComparison.Ordinal) && !type.CanonicalName.Contains("Func", StringComparison.Ordinal));
        });
    }

    private static readonly ImmutableDictionary<string, bool> Switches =
        ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false);

    private const int Shapes = 28;

    private const string Source = """
        #nullable disable
        using System;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.WorkingConstructor;

        public static class EntryPoint
        {
            internal static int Log;
            internal static object Kept;

            internal static int Note(int value)
            {
                Log = Log * 31 + value;
                return value;
            }

            public static int Trace() => Log;

            // Each shape with five sizes, an exception of one counting as its result.
            public static int Run(int shape)
            {
                Log = 17;
                var result = 0;
                for (var n = 0; n < 5; n++)
                {
                    Kept = null;
                    result = result * 97 + Note(One(shape, n));
                }
                return result;
            }

            private static int One(int shape, int n)
            {
                int result;
                try
                {
                    result = shape switch
                    {
                        0 => Checked(n == 0 ? null : new int[n]),
                        1 => Defaulted(n < 2 ? null : new Weights(n)),
                        2 => Chained(n),
                        3 => ReadsItself(n),
                        4 => ThrowsAfterTheOld(n),
                        5 => ThrowsInALoop(n),
                        6 => LetsItselfGo(n),
                        7 => PassesItself(n),
                        8 => Virtual(n),
                        9 => Loops(n),
                        10 => Catches(n),
                        11 => Initialized(n),
                        12 => Finalized(n),
                        13 => ArgumentOrder(n),
                        14 => ByReference(n),
                        15 => SmallestKey(Rows(n)),
                        16 => LargestKey(Rows(n)),
                        17 => SmallestOfTwoKeys(Rows(n)),
                        18 => ThrowingKey(Rows(n)),
                        19 => EnumeratedTwice(Rows(n)),
                        20 => SortedInts(n == 1 ? null : Many(n)),
                        21 => SortedLongs(Many(n)),
                        22 => SortedEnums(Many(n)),
                        23 => SortedDoubles(Many(n)),
                        24 => SortedTexts(Many(n)),
                        25 => SortedBackwards(Many(n)),
                        26 => EachOnce(n == 1 ? null : Many(n)),
                        _ => EachTextOnce(Many(n)),
                    };
                }
                catch (ArgumentException exception)
                {
                    result = -1000 - (exception.ParamName ?? "none").Length;
                }
                catch (InvalidOperationException)
                {
                    result = -2000;
                }
                catch (DivideByZeroException)
                {
                    result = -3000;
                }
                return result;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Checked(int[] values)
            {
                var window = new Window(values, 1);
                return window.Values.Length * 10 + window.Start;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Defaulted(Weights weights)
            {
                var scale = new Scale(weights, 3);
                return scale.Weights.Of(scale.Factor);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Chained(int n)
            {
                var range = n == 4 ? new Interval(9) : new Interval(n, n + 2);
                return range.Low * 100 + range.High * 10 + range.Length;
            }

            private static int ReadsItself(int n)
            {
                var totals = new Totals(n);
                return totals.Sum * 1000 + totals.Product;
            }

            // The object made first is still there, as it was, when the second constructor has thrown half way.
            private static int ThrowsAfterTheOld(int n)
            {
                var pair = new Halves(8, 2);
                try
                {
                    pair = new Halves(n * 4, n % 3);
                    Note(5);
                }
                catch (DivideByZeroException)
                {
                    Note(6);
                }
                return pair.First * 100 + pair.Second;
            }

            private static int ThrowsInALoop(int n)
            {
                Halves last = null;
                var sum = 0;
                for (var i = 0; i < 6; i++)
                {
                    try
                    {
                        last = new Halves(i + 1, (i + n) % 3);
                    }
                    catch (DivideByZeroException)
                    {
                        sum += last is null ? 1000 : last.First;
                    }
                    if (last is not null) sum += last.Second;
                }
                return sum;
            }

            private static int LetsItselfGo(int n)
            {
                var kept = new Registered(n);
                kept.Value++;
                return ((Registered)Kept).Value * 10 + (ReferenceEquals(kept, Kept) ? 1 : 0);
            }

            private static int PassesItself(int n)
            {
                var passed = new Passing(n);
                return passed.Value;
            }

            private static int Virtual(int n)
            {
                Shape shape = n % 2 == 0 ? new Square(n) : new Line(n);
                return shape.Area;
            }

            private static int Loops(int n)
            {
                var table = new Squares(n);
                return table.Sum + table.Count * 1000;
            }

            private static int Catches(int n)
            {
                var safe = new SafeQuotient(12, n - 1);
                return safe.Value * 10 + (safe.Failed ? 1 : 0);
            }

            private static int Initialized(int n)
            {
                Note(1);
                var counted = new Counted(n);
                Note(2);
                return counted.Value + Counted.Start;
            }

            private static int Finalized(int n)
            {
                var watched = new Watched(n);
                return watched.Value;
            }

            private static int ArgumentOrder(int n)
            {
                var window = new Window(n == 2 ? null : new int[Note(n) + 1], Note(n + 7));
                Note(9);
                return window.Start;
            }

            private static int ByReference(int n)
            {
                var next = n;
                var ticket = new Ticket(ref next);
                return ticket.Number * 10 + next;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SmallestKey(Row[] rows) => rows.OrderBy(static row => row.Key).First().Name;

            private static int LargestKey(Row[] rows) => rows.OrderByDescending(static row => row.Key).FirstOrDefault()?.Name ?? -7;

            private static int SmallestOfTwoKeys(Row[] rows) => rows.OrderBy(static row => row.Key).ThenByDescending(static row => row.Name).First().Name;

            private static int ThrowingKey(Row[] rows) => rows.OrderBy(static row => Note(12 / (row.Key - 3))).First().Name;

            private static int EnumeratedTwice(Row[] rows)
            {
                var sorted = rows.OrderBy(static row => row.Key);
                var sum = 0;
                foreach (var row in sorted) sum = sum * 7 + row.Name;
                foreach (var row in sorted) sum = sum * 5 + row.Key;
                return sum;
            }

            // What Order makes depends on the elements' type and on the comparer.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SortedInts(int[] values)
            {
                var sum = 0;
                foreach (var value in values.Order()) sum = sum * 7 + value;
                return sum;
            }

            private static int SortedLongs(int[] values)
            {
                var longs = new long[values.Length];
                for (var i = 0; i < longs.Length; i++) longs[i] = values[i] * 0x100000001L;
                var sum = 0L;
                foreach (var value in longs.OrderDescending()) sum = sum * 7 + value;
                return (int)(sum ^ sum >> 32);
            }

            private static int SortedEnums(int[] values)
            {
                var days = new DayOfWeek[values.Length];
                for (var i = 0; i < days.Length; i++) days[i] = (DayOfWeek)(values[i] & 7);
                var sum = 0;
                foreach (var day in days.Order()) sum = sum * 7 + (int)day;
                return sum;
            }

            // Zeros of both signs are equal, so their order shows whether the sort is stable.
            private static int SortedDoubles(int[] values)
            {
                var doubles = new double[values.Length];
                for (var i = 0; i < doubles.Length; i++) doubles[i] = values[i] % 3 == 0 ? (i % 2 == 0 ? 0.0 : -0.0) : i % 5 == 4 ? double.NaN : values[i] - 4.5;
                var sum = 0;
                foreach (var value in doubles.Order()) sum = sum * 7 + BitConverter.DoubleToInt64Bits(value).GetHashCode();
                return sum;
            }

            private static int SortedTexts(int[] values)
            {
                var texts = new string[values.Length];
                for (var i = 0; i < texts.Length; i++) texts[i] = i == 2 ? null : new string((char)('a' + values[i]), 1 + i % 2);
                var sum = 0;
                foreach (var text in texts.Order(StringComparer.Ordinal)) sum = sum * 7 + (text is null ? 1 : text[0] * text.Length);
                return sum;
            }

            private static int SortedBackwards(int[] values)
            {
                var sum = 0;
                foreach (var value in values.Order(new Backwards())) sum = sum * 7 + value;
                return sum;
            }

            // The set is filled at two places: with the first element and with the others.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int EachOnce(int[] values)
            {
                var sum = 0;
                foreach (var value in values.Distinct()) sum = sum * 7 + value;
                return sum;
            }

            private static int EachTextOnce(int[] values)
            {
                var seen = new System.Collections.Generic.HashSet<string>(StringComparer.OrdinalIgnoreCase) { "A", null };
                var sum = seen.Count;
                for (var i = 0; i < values.Length; i++)
                {
                    if (seen.Add(i == 5 ? null : new string((char)((i % 2 == 0 ? 'a' : 'A') + values[i]), 1))) sum = sum * 7 + i;
                }
                return sum * 31 + seen.Count;
            }

            private static int[] Many(int n)
            {
                var values = new int[n * 4];
                for (var i = 0; i < values.Length; i++) values[i] = (i * 7 + n) % 11;
                return values;
            }

            private static Row[] Rows(int n)
            {
                if (n == 1) return null;
                var rows = new Row[n * 3];
                for (var i = 0; i < rows.Length; i++) rows[i] = new Row { Key = (i * 5 + n) % 7, Name = i + 1 };
                return rows;
            }
        }

        internal sealed class Backwards : System.Collections.Generic.IComparer<int>
        {
            public int Compare(int x, int y) => EntryPoint.Note(y).CompareTo(x);
        }

        internal sealed class Row
        {
            internal int Key;
            internal int Name;
        }

        internal sealed class Window
        {
            internal readonly int[] Values;
            internal readonly int Start;

            internal Window(int[] values, int start)
            {
                EntryPoint.Note(3);
                Values = values ?? throw new ArgumentNullException(nameof(values));
                if (start > 9) throw new ArgumentOutOfRangeException(nameof(start));
                Start = start;
            }
        }

        internal sealed class Weights(int weight)
        {
            internal static readonly Weights One = new(1);

            internal int Of(int value) => value * weight;
        }

        internal sealed class Scale
        {
            internal readonly Weights Weights;
            internal readonly int Factor;

            internal Scale(Weights weights, int factor)
            {
                Weights = weights ?? Weights.One;
                Factor = factor > 2 ? factor * 2 : factor;
            }
        }

        internal class Bounded
        {
            internal readonly int High;

            protected Bounded(int high)
            {
                if (high > 20) throw new ArgumentException("too high", nameof(high));
                High = high;
            }
        }

        internal sealed class Interval : Bounded
        {
            internal readonly int Low;

            internal Interval(int low, int high) : base(high * 2)
            {
                if (low == 1) throw new InvalidOperationException();
                Low = low;
            }

            internal Interval(int only) : this(only, only + 1) => EntryPoint.Note(only);

            internal int Length => High - Low;
        }

        internal sealed class Totals
        {
            internal int Sum;
            internal int Product = 1;

            internal Totals(int n)
            {
                Sum = n + 1;
                Product = Sum * Product + 2;
                Sum += Product > 5 ? Product : -Product;
            }
        }

        internal sealed class Halves
        {
            internal int First;
            internal int Second;

            internal Halves(int value, int divisor)
            {
                First = value;
                Second = value / divisor;
            }
        }

        internal sealed class Registered
        {
            internal int Value;

            internal Registered(int value)
            {
                Value = value;
                EntryPoint.Kept = this;
            }
        }

        internal sealed class Passing
        {
            internal int Value;

            internal Passing(int value)
            {
                Value = value;
                Raise(this);
                Raise(this);
            }

            private static void Raise(Passing passing) => passing.Value = passing.Value * 3 + 1;
        }

        internal abstract class Shape
        {
            internal readonly int Area;

            protected Shape(int side) => Area = Measure(side);

            protected abstract int Measure(int side);
        }

        internal sealed class Square(int side) : Shape(side)
        {
            private readonly int _extra = side + 1;

            protected override int Measure(int side) => side * side + _extra;
        }

        internal sealed class Line(int side) : Shape(side)
        {
            private int _extra;

            protected override int Measure(int side)
            {
                _extra = side * 2;
                return _extra + 1;
            }
        }

        internal sealed class Squares
        {
            internal int Sum;
            internal int Count;

            internal Squares(int n)
            {
                for (var i = 0; i < n; i++)
                {
                    Sum += i * i;
                    Count++;
                }
            }
        }

        internal sealed class SafeQuotient
        {
            internal int Value;
            internal bool Failed;

            internal SafeQuotient(int value, int divisor)
            {
                try
                {
                    Value = value / divisor;
                }
                catch (DivideByZeroException)
                {
                    Failed = true;
                }
            }
        }

        internal sealed class Counted
        {
            internal static readonly int Start;
            internal readonly int Value;

            static Counted() => Start = EntryPoint.Note(11);

            internal Counted(int value)
            {
                if (value == 3) throw new InvalidOperationException();
                Value = value;
            }
        }

        internal sealed class Watched
        {
            internal readonly int Value;

            internal Watched(int value) => Value = value > 2 ? value : EntryPoint.Note(value);

            ~Watched() => Value.ToString();
        }

        internal sealed class Ticket
        {
            internal readonly int Number;

            internal Ticket(ref int next)
            {
                if (next == 4) next = 0;
                Number = next++;
            }
        }
        """;
}
