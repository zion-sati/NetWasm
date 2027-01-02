// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// ValueType's Equals and GetHashCode, against desktop .NET, for structs whose fields' types have an Equals of their own:
// whom it asks, how often and with what, and that equal values are found by every collection and comparer that asks it.
public sealed class StructEqualityCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void EqualStructsAreFoundWhereverTheyAreLookedFor() => runner.Run(new(
        "StructEqualityKeys", "NetWasm.Correctness.StructEqualityKeys", Keys, [.. Enumerable.Range(0, 52)])
    {
        ExposesLegacyTrace = false,
        ReportAllMismatches = true,
    });

    // The compiler calls the fields' methods where no body names them: what they allocate, throw and change is seen, and so
    // is a class that reaches an Equals through such a comparison alone.
    [Fact]
    public void AFieldsOwnMethodRunsAsAnyOtherCall() => runner.Run(new(
        "StructEqualityCalls", "NetWasm.Correctness.StructEqualityCalls", Calls, [.. Enumerable.Range(0, 27)])
    {
        ExposesLegacyTrace = false,
        ReportAllMismatches = true,
    });

    [Fact]
    public void AnInlineArrayIsRefusedWhereDotNetRefusesIt() => runner.Run(new(
        "StructEqualityInlineArrays", "NetWasm.Correctness.StructEqualityInlineArrays", InlineArrays, [.. Enumerable.Range(0, 39)])
    {
        ExposesLegacyTrace = false,
        ReportAllMismatches = true,
    });

    // The core library's structs, whose Equals(T) the compiler asks in place of Equals(object), on the values that matter:
    // both and the comparison of a struct that holds one agree, and give desktop's answer (StructComparisonLibraryAuditTests).
    [Fact]
    public void BothEqualsOfALibraryStructAnswerAlike() => runner.Run(new(
        "StructEqualityLibrary", "NetWasm.Correctness.StructEqualityLibrary", Library, [.. Enumerable.Range(0, 24)])
    {
        ExposesLegacyTrace = false,
        ReportAllMismatches = true,
    });

    private const string Library = """
        using System;
        using System.Diagnostics;
        using System.Numerics;
        using System.Text;
        using System.Threading;

        namespace NetWasm.Correctness.StructEqualityLibrary;

        // Its two methods answer differently.
        public struct Split : IEquatable<Split>
        {
            public int Id;
            public bool Equals(Split other) => Id == other.Id;
            public override bool Equals(object? other) => other is Split;
            public override int GetHashCode() => 1;
        }

        public struct Holder<T> where T : struct { public T Value; public int Id; }
        public struct MaybeHolder<T> where T : struct { public T? Value; public int Id; }

        public static class EntryPoint
        {
            // A bit for each pair of the values that is equal; -1 where one of the ways to ask disagrees.
            private static int Ask<T>(params T[] values) where T : struct, IEquatable<T>
            {
                var equal = 0;
                foreach (var left in values)
                {
                    foreach (var right in values)
                    {
                        var typed = left.Equals(right);
                        if (left.Equals((object)right) != typed) return -1;
                        if (new Holder<T> { Value = left }.Equals(new Holder<T> { Value = right }) != typed) return -1;
                        if (new MaybeHolder<T> { Value = left }.Equals(new MaybeHolder<T> { Value = right }) != typed) return -1;
                        equal = equal * 2 + (typed ? 1 : 0);
                    }

                    if (new MaybeHolder<T> { Value = left }.Equals(new MaybeHolder<T>())) return -2;
                    if (new MaybeHolder<T>().Equals(new MaybeHolder<T> { Value = left })) return -3;
                }

                return equal;
            }

            private static readonly int[] Numbers = [1, 2, 3];
            private static readonly double OtherNaN = BitConverter.Int64BitsToDouble(-1);

            public static int Run(int input) => input switch
            {
                0 => Ask(1.0m, 1.00m, -1m, 0m, -0.0m),
                1 => Ask(new DateTime(5, DateTimeKind.Utc), new DateTime(5, DateTimeKind.Local), new DateTime(5), new DateTime(6)),
                2 => Ask(new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 1, 1, 14, 0, 0, TimeSpan.FromHours(2)),
                    new DateTimeOffset(2026, 1, 1, 12, 0, 0, TimeSpan.FromHours(2))),
                3 => Ask(new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 2), default),
                4 => Ask(new TimeOnly(1, 2), new TimeOnly(1, 3), default),
                5 => Ask(TimeSpan.FromSeconds(1), TimeSpan.FromMilliseconds(1000), TimeSpan.Zero, -TimeSpan.Zero),
                6 => Ask(new Guid(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11), new Guid(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 12), Guid.Empty),
                7 => Ask(new Index(1), ^1, new Index(0), ^0),
                8 => Ask(1..2, 1..^2, ^1.., ..),
                9 => Ask(Numbers.AsMemory(), Numbers.AsMemory(0, 3), Numbers.AsMemory(1), new Memory<int>([1, 2, 3]), default),
                10 => Ask<ReadOnlyMemory<int>>(Numbers.AsMemory(), Numbers.AsMemory(1), new ReadOnlyMemory<int>([1, 2, 3]), default),
                11 => Ask(default(ValueTuple), new ValueTuple()),
                12 => Ask(Half.NaN, BitConverter.UInt16BitsToHalf(0xFFFF), (Half)0f, Half.NegativeZero, Half.One),
                13 => Ask((double.NaN, 1), (OtherNaN, 1), (0.0, 1), (-0.0, 1)),
                14 => Ask((float.NaN, "a"), (float.NaN, "b"), (0f, "a"), (-0f, "a"), (0f, null)),
                15 => Ask((new Split { Id = 1 }, 1), (new Split { Id = 1 }, 1), (new Split { Id = 2 }, 1), (new Split { Id = 2 }, 2)),
                16 => Ask((1.0m, new DateTime(5, DateTimeKind.Utc)), (1.00m, new DateTime(5, DateTimeKind.Local)), (2m, new DateTime(5))),
                17 => Ask(new Vector4(float.NaN), new Vector4(0f), new Vector4(-0f), new Vector4(0f, 0f, 0f, float.NaN)),
                18 => Ask(new Vector2(float.NaN, 1), new Vector2(0f, 1), new Vector2(-0f, 1)),
                19 => Ask((Int128)1, -1, Int128.MaxValue),
                20 => Ask(new Rune('a'), new Rune('b')),
                21 => Ask(ActivityTraceId.CreateFromString("0af7651916cd43dd8448eb211c80319c"), ActivityTraceId.CreateFromString("0af7651916cd43dd8448eb211c80319d"), default),
                22 => Ask(ActivitySpanId.CreateFromString("b7ad6b7169203331"), ActivitySpanId.CreateFromString("b7ad6b7169203332"), default),
                _ => Ask(CancellationToken.None, new CancellationToken(true), new CancellationToken(false)),
            };

            public static int Trace() => 0;
        }
        """;

    private const string Keys = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Linq.Expressions;

        namespace NetWasm.Correctness.StructEqualityKeys;

        public enum Color : byte { Red, Green }
        public struct Money { public decimal Amount; public override string ToString() => "money"; }
        public struct NamedMoney { public string? Name; public decimal Amount; }
        public struct MaybeMoney { public decimal? Amount; public int Id; }
        public struct Purse { public Money Money; public int Count; }
        public struct MaybePurse { public Purse? Purse; }
        public struct Moment { public DateTime At; }
        public struct Offset { public DateTimeOffset At; }
        public struct Span { public TimeSpan Length; public Guid Id; }
        public struct Halves { public Half Value; }
        public struct Floats { public float Single; public double Double; }
        public struct MaybeFloat { public double? Value; }
        public struct Colored { public Color Color; public Color? Maybe; public nint Native; }
        public struct Pair<T> { public T First; public T Second; }
        public struct Outer<T> where T : struct { public Pair<T> Pair; public T? Maybe; }
        public struct Tupled { public (decimal, string) Item; }
        public struct Keyed { public KeyValuePair<decimal, string> Item; }
        public record struct Point(decimal X, string Name);
        public struct Pointed { public Point Point; }

        // Equal without regard to Second.
        public struct Loose
        {
            public int First, Second;
            public override bool Equals(object? other) => other is Loose loose && loose.First == First;
            public override int GetHashCode() => First;
        }

        #pragma warning disable CS0659
        public struct LooseWithoutHash
        {
            public int First, Second;
            public override bool Equals(object? other) => other is LooseWithoutHash loose && loose.First == First;
        }
        #pragma warning restore CS0659

        public struct HashOnly
        {
            public decimal First; public int Second;
            public override int GetHashCode() => Second;
        }

        public struct Loosely { public Loose Value; public int Id; }
        public struct LooselyFirst { public LooseWithoutHash Value; public int Id; }
        public struct LooselyLast { public int Id; public LooseWithoutHash Value; }
        public struct MaybeLoose { public int Id; public Loose? Value; }
        public struct MaybeLooseWithoutHash { public LooseWithoutHash? Value; }
        public struct Hashed { public HashOnly Value; public int Id; }

        // ValueType asks the Equals that takes an object, and this one answers the two differently.
        public struct Split : IEquatable<Split>
        {
            public int Id;
            public bool Equals(Split other) => false;
            public override bool Equals(object? other) => other is Split;
            public override int GetHashCode() => 1;
        }

        public struct Splitting { public Split Value; }
        public struct MaybeSplitting { public Split? Value; }
        public struct Segment { public ArraySegment<int> Value; }
        public struct MaybeMoment { public DateTime? At; public int Id; }

        // Its Equals and GetHashCode are ValueType's, asked for by name.
        public struct Based
        {
            public decimal Amount; public int Id;
            public override bool Equals(object? other) => base.Equals(other);
            public override int GetHashCode() => base.GetHashCode();
        }

        public static class EntryPoint
        {
            private static readonly int[] Numbers = [1, 2, 3];

            // One bit for each place that compares the two, and one for equal hash codes of equal values.
            private static int Compare<T>(T left, T right) where T : struct
            {
                var found = 0;
                if (left.Equals(right)) found |= 1;
                object boxed = left;
                if (boxed.Equals(right)) found |= 2;
                if (EqualityComparer<T>.Default.Equals(left, right)) found |= 4;
                if (new Dictionary<T, int> { [left] = 1 }.ContainsKey(right)) found |= 8;
                if (new HashSet<T> { left }.Contains(right)) found |= 16;
                if (new[] { left, right }.Distinct().Count() == 1) found |= 32;
                if (object.Equals(left, right)) found |= 64;
                if (Array.IndexOf(new[] { left }, right) == 0) found |= 128;
                if ((found & 1) != 0 && left.GetHashCode() == right.GetHashCode()) found |= 256;
                if ((found & 1) != 0 && boxed.GetHashCode() == ((object)right).GetHashCode()) found |= 512;
                if (((T?)left).Equals(right)) found |= 1024;
                return found;
            }

            private static int InTrees(Money left, Money right)
            {
                Expression<Func<Money, Money, bool>> asked = (a, b) => a.Equals(b);
                Expression<Func<Money, int>> hashed = a => a.GetHashCode();
                var found = 0;
                foreach (var interpreted in new[] { false, true })
                {
                    if (asked.Compile(interpreted)(left, right)) found |= interpreted ? 2 : 1;
                    var hash = hashed.Compile(interpreted);
                    if (hash(left) == hash(right)) found |= interpreted ? 8 : 4;
                }
                return found;
            }

            public static int Run(int input)
            {
                var nan = BitConverter.Int64BitsToDouble(0x7ff8000000000001);
                var at = new DateTime(2026, 1, 2, 3, 4, 5, DateTimeKind.Utc);
                var id = new Guid(1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11);
                return input switch
                {
                    0 => Compare(new Money { Amount = 1.0m }, new Money { Amount = 1.00m }),
                    1 => Compare(new Money { Amount = 1.0m }, new Money { Amount = 1.01m }),
                    2 => Compare(new NamedMoney { Name = "a", Amount = 1.0m }, new NamedMoney { Name = "a", Amount = 1.00m }),
                    3 => Compare(new NamedMoney { Name = "a", Amount = 1.0m }, new NamedMoney { Name = "b", Amount = 1.00m }),
                    4 => Compare(new NamedMoney { Amount = 1.0m }, new NamedMoney { Amount = 1.00m }),
                    5 => Compare(new MaybeMoney { Amount = 1.0m }, new MaybeMoney { Amount = 1.00m }),
                    6 => Compare(new MaybeMoney { Id = 3 }, new MaybeMoney { Id = 3 }),
                    7 => Compare(new MaybeMoney { Amount = 1.0m }, new MaybeMoney()),
                    8 => Compare(new MaybeMoney(), new MaybeMoney { Amount = 0m }),
                    9 => Compare(new Purse { Money = new Money { Amount = 1.0m }, Count = 1 }, new Purse { Money = new Money { Amount = 1.00m }, Count = 1 }),
                    10 => Compare(new Purse { Money = new Money { Amount = 1.0m }, Count = 1 }, new Purse { Money = new Money { Amount = 1.00m }, Count = 2 }),
                    11 => Compare(new MaybePurse { Purse = new Purse { Money = new Money { Amount = 1.0m } } }, new MaybePurse { Purse = new Purse { Money = new Money { Amount = 1.00m } } }),
                    12 => Compare(new MaybePurse(), new MaybePurse()),
                    13 => Compare(new Moment { At = at }, new Moment { At = DateTime.SpecifyKind(at, DateTimeKind.Unspecified) }),
                    14 => Compare(new Moment { At = at }, new Moment { At = at.AddTicks(1) }),
                    15 => Compare(new Offset { At = new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.FromHours(2)) }, new Offset { At = new DateTimeOffset(2026, 1, 1, 8, 0, 0, TimeSpan.Zero) }),
                    16 => Compare(new Span { Length = TimeSpan.FromSeconds(1), Id = id }, new Span { Length = TimeSpan.FromSeconds(1), Id = id }),
                    17 => Compare(new Span { Length = TimeSpan.FromSeconds(1), Id = id }, new Span { Length = TimeSpan.FromSeconds(1) }),
                    18 => Compare(new Halves { Value = Half.NaN }, new Halves { Value = -Half.NaN }),
                    19 => Compare(new Halves { Value = Half.Zero }, new Halves { Value = Half.NegativeZero }),
                    20 => Compare(new Floats { Single = float.NaN, Double = double.NaN }, new Floats { Single = float.NaN, Double = nan }),
                    21 => Compare(new Floats { Single = 0f, Double = 0d }, new Floats { Single = -0f, Double = -0d }),
                    22 => Compare(new Floats { Single = 1f, Double = 2d }, new Floats { Single = 1f, Double = 3d }),
                    23 => Compare(new MaybeFloat { Value = 0d }, new MaybeFloat { Value = -0d }),
                    24 => Compare(new MaybeFloat { Value = double.NaN }, new MaybeFloat { Value = nan }),
                    25 => Compare(new MaybeFloat { Value = 0d }, new MaybeFloat()),
                    26 => Compare(new Colored { Color = Color.Green, Maybe = Color.Red, Native = 5 }, new Colored { Color = Color.Green, Maybe = Color.Red, Native = 5 }),
                    27 => Compare(new Colored { Maybe = Color.Red }, new Colored()),
                    28 => Compare(new Pair<decimal> { First = 1.0m, Second = 2m }, new Pair<decimal> { First = 1.00m, Second = 2.0m }),
                    29 => Compare(new Pair<int> { First = 1, Second = 2 }, new Pair<int> { First = 1, Second = 2 }),
                    30 => Compare(new Pair<string> { First = "a", Second = new string('b', 2) }, new Pair<string> { First = "a", Second = "bb" }),
                    31 => Compare(new Outer<decimal> { Pair = new() { First = 1.0m }, Maybe = 3.0m }, new Outer<decimal> { Pair = new() { First = 1m }, Maybe = 3m }),
                    32 => Compare(new Outer<Loose> { Maybe = new Loose { First = 1 } }, new Outer<Loose> { Maybe = new Loose { First = 1, Second = 9 } }),
                    33 => Compare(new Tupled { Item = (1.0m, "a") }, new Tupled { Item = (1.00m, "a") }),
                    34 => Compare(new Keyed { Item = new(1.0m, "a") }, new Keyed { Item = new(1.00m, "a") }),
                    35 => Compare(new Pointed { Point = new(1.0m, "a") }, new Pointed { Point = new(1.00m, "a") }),
                    36 => Compare(new Point(1.0m, "a"), new Point(1.00m, "a")),
                    37 => Compare(new Loosely { Value = new() { First = 1, Second = 2 } }, new Loosely { Value = new() { First = 1, Second = 3 } }),
                    38 => Compare(new LooselyFirst { Value = new() { First = 1, Second = 2 } }, new LooselyFirst { Value = new() { First = 1, Second = 3 } }),
                    39 => Compare(new LooselyLast { Id = 4, Value = new() { First = 1, Second = 2 } }, new LooselyLast { Id = 4, Value = new() { First = 1, Second = 3 } }),
                    40 => Compare(new MaybeLoose { Value = new Loose { First = 1, Second = 2 } }, new MaybeLoose { Value = new Loose { First = 1, Second = 3 } }),
                    41 => Compare(new Hashed { Value = new() { First = 1m, Second = 2 } }, new Hashed { Value = new() { First = 1m, Second = 2 } }),
                    42 => Compare(new Based { Amount = 1.0m, Id = 1 }, new Based { Amount = 1.00m, Id = 1 }),
                    43 => Compare(new Based { Amount = 1.0m, Id = 1 }, new Based { Amount = 1.00m, Id = 2 }),
                    44 => InTrees(new Money { Amount = 1.0m }, new Money { Amount = 1.00m }),
                    45 => Compare(new Splitting { Value = new() { Id = 1 } }, new Splitting { Value = new() { Id = 2 } }),
                    46 => Compare(new MaybeSplitting { Value = new Split { Id = 1 } }, new MaybeSplitting { Value = new Split { Id = 2 } }),
                    47 => Compare(new Segment { Value = Numbers }, new Segment { Value = Numbers }),
                    48 => Compare(new MaybeMoment { At = new DateTime(5, DateTimeKind.Utc) }, new MaybeMoment { At = new DateTime(5, DateTimeKind.Local) }),
                    49 => Compare(new MaybeMoment { At = new DateTime(0) }, new MaybeMoment()),
                    50 => Compare(new MaybeMoment(), new MaybeMoment { At = new DateTime(0) }),
                    _ => Compare(new MaybeLooseWithoutHash { Value = new LooseWithoutHash { First = 1 } }, new MaybeLooseWithoutHash { Value = new LooseWithoutHash { First = 1 } }),
                };
            }

            public static int Trace() => 0;
        }
        """;

    private const string Calls = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.StructEqualityCalls;

        public struct Yes
        {
            public int Id;
            public override bool Equals(object? other) { EntryPoint.Calls++; if (other is null) EntryPoint.Nulls++; return true; }
            public override int GetHashCode() { EntryPoint.Hashes++; return 7; }
        }

        public struct No
        {
            public int Id;
            public override bool Equals(object? other) { EntryPoint.Calls++; return false; }
            public override int GetHashCode() => 7;
        }

        public struct Throwing
        {
            public int Id;
            public override bool Equals(object? other) => throw new InvalidOperationException("equals " + Id);
            public override int GetHashCode() => throw new NotSupportedException("hash " + Id);
        }

        public struct Changing
        {
            public int Asked;
            public override bool Equals(object? other) { Asked++; EntryPoint.Calls += Asked; return true; }
            public override int GetHashCode() { Asked++; return Asked; }
        }

        // Fills the heap between the fields it stands among.
        public struct Allocating
        {
            public string? Text;
            public override bool Equals(object? other)
            {
                EntryPoint.Churn();
                return other is Allocating { Text: var text } && string.Concat(Text, "!") == string.Concat(text, "!");
            }
            public override int GetHashCode() { EntryPoint.Churn(); return string.Concat(Text, "!").Length; }
        }

        public struct HoldsYes { public Yes Value; public int Id; }
        public struct HoldsMaybeYes { public Yes? Value; public int Id; }
        public struct HoldsNo { public No Value; }
        public struct HoldsMaybeNo { public No? Value; }
        public struct HoldsThrowing { public int First; public Throwing Value; }
        public struct HoldsChanging { public Changing Value; public int Id; }
        public struct HoldsAllocating { public string? Before; public Allocating Value; public string? After; public Allocating? Maybe; public object? Last; }
        [InlineArray(3)] public struct Three { public Allocating First; }
        public struct HoldsThree { public Three Values; public string? After; }
        [InlineArray(3)]
        public struct OwnThree
        {
            public int First;
            public override bool Equals(object? other) { EntryPoint.Churn(); return other is OwnThree; }
            public override int GetHashCode() => 3;
        }
        public struct HoldsOwnThree { public string? Before; public OwnThree Values; public string? After; }

        public abstract class Key
        {
            public int Id;
            public abstract int Read();
            public override bool Equals(object? other) => other is Key key && key.Read() == Read();
            public override int GetHashCode() => Read();
        }
        public sealed class Large : Key { public long A = 11, B = 22; public override int Read() => (int)(A + B) + Id; }
        public sealed class Small : Key { public override int Read() => 1000 + Id; }
        public struct Asking
        {
            public Key? Key;
            public override bool Equals(object? other) => other is Asking asking && object.Equals(Key, asking.Key);
            public override int GetHashCode() => Key?.GetHashCode() ?? 0;
        }
        public struct HoldsKey { public Key? Key; public int Id; }
        public struct HoldsAsking { public Asking Value; public int Id; }
        public sealed class Box { public HoldsAllocating Held; }

        public static class EntryPoint
        {
            public static int Calls, Nulls, Hashes;

            public static void Churn()
            {
                Calls++;
                for (var index = 0; index < 8; index++) _ = new string('x', 20 + index);
            }

            private static string Text(string start) => string.Concat(start, start.Length.ToString());

            private static HoldsAllocating Hold(string text) => new()
            {
                Before = Text(text), Value = new() { Text = Text(text) }, After = Text(text + "a"),
                Maybe = new Allocating { Text = Text(text + "m") }, Last = Text(text + "l"),
            };

            private static HoldsThree HoldThree(string text)
            {
                var held = new HoldsThree { After = Text(text) };
                for (var index = 0; index < 3; index++) held.Values[index].Text = Text(text + index);
                return held;
            }

            [MethodImpl(MethodImplOptions.NoInlining)] private static HoldsAllocating[] Array(string text) => [Hold("other"), Hold(text)];
            [MethodImpl(MethodImplOptions.NoInlining)] private static bool Same(HoldsKey left, object right) => left.Equals(right);
            [MethodImpl(MethodImplOptions.NoInlining)] private static bool Both(object left, object right) => object.Equals(left, right);

            // The hash code of .NET asks only the first field that is no null, and this one all of them.
            private static bool Uncounted(bool answer) { Calls = 0; return answer; }

            private static bool Answer(int input)
            {
                switch (input)
                {
                    case 0: return new HoldsYes().Equals(new HoldsYes { Value = new() { Id = 1 } });
                    case 1: return new HoldsYes().Equals(new HoldsYes { Id = 1 });
                    case 2: return new HoldsNo().Equals(new HoldsNo());
                    case 3: return new HoldsMaybeNo().Equals(new HoldsMaybeNo());
                    case 4: return new HoldsMaybeNo { Value = new No() }.Equals(new HoldsMaybeNo { Value = new No() });
                    case 5: return new HoldsMaybeYes { Value = new Yes() }.Equals(new HoldsMaybeYes());
                    case 6: return new HoldsMaybeYes().Equals(new HoldsMaybeYes { Value = new Yes() });
                    case 7: return new HoldsYes().Equals(null);
                    case 8: return new HoldsYes().Equals(new HoldsNo());
                    case 9: return new HoldsYes().GetHashCode() == new HoldsYes { Value = new() { Id = 3 } }.GetHashCode();
                    case 10: return new HoldsMaybeYes { Value = new Yes() }.GetHashCode() == new HoldsMaybeYes { Value = new Yes() }.GetHashCode();
                    case 11: return new HoldsThrowing { First = 1 }.Equals(new HoldsThrowing { First = 2 });
                    case 12: return new HoldsThrowing { First = 1, Value = new() { Id = 4 } }.Equals(new HoldsThrowing { First = 1 });
                    case 13:
                        {
                            var held = new HoldsChanging();
                            object boxed = held;
                            var answer = held.Equals(boxed) & held.Equals(boxed) & boxed.Equals(held);
                            return answer & held.Value.Asked == 0 & ((HoldsChanging)boxed).Value.Asked == 0;
                        }
                    case 14:
                        {
                            var held = new HoldsChanging();
                            return held.GetHashCode() == held.GetHashCode() & held.Value.Asked == 0;
                        }
                    case 15: return Hold("text").Equals(Hold("text"));
                    case 16: return Array("text")[1].Equals(Hold("text"));
                    case 17: return new Box { Held = Hold("text") }.Held.Equals(Array("text")[1]);
                    case 18: return Both(Hold("text"), Hold("texts"));
                    case 19: return Uncounted(Hold("text").GetHashCode() == Array("text")[1].GetHashCode());
                    case 20: return Uncounted(new HashSet<HoldsAllocating> { Hold("a"), Hold("bb"), Hold("text") }.Contains(Hold("text")));
                    case 21: return Uncounted(HoldThree("text").GetHashCode() == HoldThree("text").GetHashCode());
                    case 22: return new HoldsOwnThree { After = Text("a") }.Equals(new HoldsOwnThree { After = Text("a") });
                    // The program's own object.Equals only ever takes a Large.
                    case 23: return Both(new Large { Id = 1 }, new Large { Id = 1 }) & !Both(new Large { Id = 1 }, new Large { Id = 2 });
                    case 24: return Same(new() { Key = new Small { Id = 1 } }, new HoldsKey { Key = new Small { Id = 1 } });
                    case 25: return Same(new() { Key = new Small { Id = 1 } }, new HoldsKey { Key = new Small { Id = 2 } });
                    default:
                        return new HoldsAsking { Value = new() { Key = new Small { Id = 1 } } }
                            .Equals(new HoldsAsking { Value = new() { Key = new Small { Id = 1 } } });
                }
            }

            public static int Run(int input)
            {
                Calls = Nulls = Hashes = 0;
                int answer;
                try
                {
                    answer = Answer(input) ? 1 : 0;
                }
                catch (InvalidOperationException failure)
                {
                    answer = 2 + failure.Message.Length;
                }
                return answer + 100 * Calls + 10000 * Nulls + 100000 * Math.Min(Hashes, 1);
            }

            public static int Trace() => 0;
        }
        """;

    // .NET refuses to compare an inline array, or to take its hash code, unless it overrides the method, but takes that of a
    // struct that holds one. After it did, it compares such an array by its first element in that process, so no array whose
    // holder is hashed here is compared.
    private const string InlineArrays = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        #pragma warning disable CS0659 // An Equals without a GetHashCode is one of the cases.

        namespace NetWasm.Correctness.StructEqualityInlineArrays;

        [InlineArray(3)] public struct Three { private int _first; }
        [InlineArray(3)] public struct ThreeTexts { private string? _first; }
        [InlineArray(3)] public struct Hashed { private int _first; }
        [InlineArray(3)] public struct InMaybe { private int _first; }
        [InlineArray(2)] public struct HashedTexts { private string? _first; }
        [InlineArray(3)] public struct EqualsAlone { private int _first; public override bool Equals(object? other) => other is EqualsAlone; }
        [InlineArray(3)]
        public struct Own
        {
            private int _first;
            public override bool Equals(object? other) { EntryPoint.Asked += "o"; return other is Own; }
            public override int GetHashCode() => 3;
        }

        public struct Asks
        {
            public int Id;
            public override bool Equals(object? other) { EntryPoint.Asked += Id; return other is Asks asks && asks.Id == Id; }
            public override int GetHashCode() => Id;
        }
        public struct Throws { public int Id; public override bool Equals(object? other) => throw new InvalidOperationException(); public override int GetHashCode() => Id; }

        public struct ThenNumber { public Three Array; public int Id; }
        public struct ThenText { public Three Array; public string? Text; }
        public struct ThenAsks { public Three Array; public Asks Last; }
        public struct Between { public Asks First; public Three Array; public Asks Last; }
        public struct Behind { public int Id; public Three Array; }
        public struct BehindThrows { public Throws First; public Three Array; }
        public struct Two { public Three Array; public Three Again; public int Id; }
        public struct TextsThenNumber { public ThreeTexts Array; public int Id; }
        public struct Maybe { public Three? Array; public int Id; }
        public struct HoldsBehind { public Behind Value; public string? Text; }
        public struct HoldsOwn { public Own Array; public int Id; }

        public struct HashFirst { public Hashed Array; public string? Text; }
        public struct HashBehind { public int Id; public Hashed Array; }
        public struct HashAlone { public Hashed Array; }
        public struct HashTexts { public string? Text; public HashedTexts Array; }
        public struct HashMaybe { public InMaybe? Array; public int Id; }
        public struct HashBehindMaybe { public int Id; public InMaybe? Array; }
        public struct HashHoldsMaybe { public int Id; public HashMaybe? Value; }

        public static class EntryPoint
        {
            public static string Asked = "";

            private static Hashed Filled(int value)
            {
                var array = new Hashed();
                for (var index = 0; index < 3; index++) array[index] = value + index;
                return array;
            }

            private static bool Answer(int input) => input switch
            {
                0 => new Three().Equals(new Three()),
                1 => new Three().Equals(null),
                2 => new Three().Equals(3),
                3 => new Three().GetHashCode() == 0,
                4 => new ThreeTexts().Equals(new ThreeTexts()),
                5 => new ThreeTexts().GetHashCode() == 0,
                6 => object.Equals(new Three(), new Three()),
                7 => EqualityComparer<Three>.Default.Equals(new Three(), new Three()),
                8 => (new Three(), 1).Equals((new Three(), 1)),
                9 => new ThenNumber { Id = 1 }.Equals(new ThenNumber()),
                10 => new ThenNumber { Id = 1 }.Equals(new ThenNumber { Id = 1 }),
                11 => new ThenText { Text = "a" }.Equals(new ThenText()),
                12 => new ThenAsks { Last = new() { Id = 1 } }.Equals(new ThenAsks()),
                13 => new Between { First = new() { Id = 1 } }.Equals(new Between()),
                14 => new Between { Last = new() { Id = 1 } }.Equals(new Between()),
                15 => new Behind { Id = 1 }.Equals(new Behind()),
                16 => new Behind { Id = 1 }.Equals(new Behind { Id = 1 }),
                17 => new BehindThrows().Equals(new BehindThrows()),
                18 => new Two { Id = 1 }.Equals(new Two()),
                19 => new TextsThenNumber { Id = 1 }.Equals(new TextsThenNumber()),
                20 => new Maybe().Equals(new Maybe()),
                21 => new Maybe { Array = new Three() }.Equals(new Maybe()),
                22 => new Maybe { Array = new Three() }.Equals(new Maybe { Array = new Three() }),
                23 => new HoldsBehind { Value = new() { Id = 1 } }.Equals(new HoldsBehind()),
                24 => new HoldsBehind().Equals(new HoldsBehind()),
                25 => new Own().Equals(new Own()) & new Own().GetHashCode() == 3,
                26 => new HoldsOwn { Id = 1 }.Equals(new HoldsOwn { Id = 1 }),
                27 => new HoldsOwn().GetHashCode() == new HoldsOwn().GetHashCode(),
                28 => new EqualsAlone().Equals(new EqualsAlone()),
                29 => new EqualsAlone().GetHashCode() == 0,
                30 => new HashFirst { Array = Filled(3), Text = "a" }.GetHashCode() == new HashFirst { Array = Filled(3), Text = "a" }.GetHashCode(),
                31 => new HashBehind { Array = Filled(3) }.GetHashCode() == new HashBehind { Array = Filled(3) }.GetHashCode(),
                32 => new HashAlone { Array = Filled(3) }.GetHashCode() == new HashAlone { Array = Filled(3) }.GetHashCode(),
                33 => new HashTexts { Text = "a" }.GetHashCode() == new HashTexts { Text = "a" }.GetHashCode(),
                34 => new HashMaybe { Array = new InMaybe() }.GetHashCode() == 0,
                35 => new HashMaybe().GetHashCode() == new HashMaybe().GetHashCode(),
                36 => new HashBehindMaybe { Array = new InMaybe() }.GetHashCode() == new HashBehindMaybe { Array = new InMaybe() }.GetHashCode(),
                37 => new HashHoldsMaybe { Value = new HashMaybe { Array = new InMaybe() } }.GetHashCode() ==
                    new HashHoldsMaybe { Value = new HashMaybe { Array = new InMaybe() } }.GetHashCode(),
                _ => new Dictionary<HashAlone, int> { [new() { Array = Filled(3) }] = 1, [new() { Array = Filled(5) }] = 2 }.Count == 2,
            };

            public static int Run(int input)
            {
                Asked = "";
                int answer;
                try
                {
                    answer = Answer(input) ? 1 : 0;
                }
                catch (NotSupportedException)
                {
                    answer = 2;
                }
                catch (InvalidOperationException)
                {
                    answer = 3;
                }
                return Asked.Length * 1000 + (Asked.Length == 0 ? 0 : Asked[0]) * 10000 + answer;
            }

            public static int Trace() => 0;
        }
        """;
}
