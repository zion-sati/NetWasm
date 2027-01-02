// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Struct arguments that a method stores whole: into fields, array elements, through references and into locals. Their fields go from the parameters
// to the storage, with the store's own checks before them and its write barrier after them.
public sealed class StoredStructArgumentCorpusTests(CorrectnessTestRunner runner)
{
    private const string InProcess = "Release-Wasm32-Optimized-Linked";

    [Theory]
    [InlineData(FinalWasmOptimization.O0, "Debug-Wasm32-Direct-Linked")]
    [InlineData(FinalWasmOptimization.O1, InProcess)]
    [InlineData(FinalWasmOptimization.O3, InProcess)]
    [InlineData(FinalWasmOptimization.Oz, InProcess)]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked")]
    public void TheStorageHoldsTheArgument(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new("StoredStructArguments", "NetWasm.Correctness.StoredStructArguments", Source, [.. Enumerable.Range(0, 28)])
        {
            Optimization = optimization,
            AllowUnsafe = true,
            ReportAllMismatches = true,
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.StoredStructArguments;

        public struct Pair
        {
            public int First;
            public string Second;

            public Pair(int first, string second)
            {
                First = first;
                Second = second;
            }

            public override string ToString() => First + Second;
        }

        // The bytes between its fields are zero, whoever writes it.
        public struct Padded : IEquatable<Padded>
        {
            public byte Small;
            public long Large;
            public short Last;

            public unsafe bool Equals(Padded other)
            {
                fixed (Padded* self = &this) return new ReadOnlySpan<byte>(self, sizeof(Padded)).SequenceEqual(new ReadOnlySpan<byte>(&other, sizeof(Padded)));
            }

            public override string ToString() => Small + "," + Large + "," + Last;
        }

        public sealed class Line
        {
            public static Pair Latest;

            public readonly string Name;
            public decimal Price;
            public double? Weight;
            public Pair Owner;
            public Padded Padded;
            public Line Next;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public Line(string name, decimal price, double? weight, Pair owner)
            {
                Name = name;
                Price = price;
                Weight = weight;
                Owner = owner;
            }

            public override string ToString() => Name + " " + Price + " " + (Weight is { } weight ? (int)(weight * 8) : -1) + " " + Owner + " " + Padded;
        }

        public struct Holder
        {
            public Pair Pair;
            public DateTime When;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void Set(Pair pair, DateTime when)
            {
                Pair = pair;
                When = when;
            }
        }

        public sealed class Box<T>
        {
            public T Value;
            private T[] _items = new T[1];
            private int _count;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void Set(T value) => Value = value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            public void Add(T value)
            {
                if (_count == _items.Length) Array.Resize(ref _items, _count * 2);
                _items[_count++] = value;
            }

            public T this[int index] => _items[index];
        }

        public static class EntryPoint
        {
            private static readonly List<Line> s_kept = new();

            public static int Run(int input)
            {
                int seed = input / 14;
                var pair = new Pair(input * 3, Text("p", seed));
                string text = (input % 14) switch
                {
                    0 => Constructed(pair, seed),
                    1 => FieldOfNothing(pair, seed),
                    2 => Elements(pair, seed),
                    3 => ElementOutside(pair, seed),
                    4 => ThroughReferences(pair, seed),
                    5 => Generic(pair, seed),
                    6 => ReadAfterTheStore(pair, seed),
                    7 => Inside(pair, seed),
                    8 => Twice(pair, seed),
                    9 => Old(pair, seed),
                    10 => WithPadding(seed),
                    11 => Static(pair, seed),
                    12 => Filtered(pair, seed),
                    _ => OnOnePath(pair, seed),
                };
                int hash = 17;
                foreach (char character in text) hash = hash * 31 + character;
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Text(string text, int number) => text + number;

            private static string Constructed(Pair pair, int seed)
            {
                var first = new Line(Text("a", seed), 1.25m * seed - 3, seed == 0 ? null : seed / 8.0, pair);
                var second = new Line(Text("b", seed), decimal.MaxValue, -0.0, new Pair(seed, null)) { Next = first };
                return first + "|" + second + "|" + second.Next.Owner;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetOwner(Line line, Pair owner) => line.Owner = owner;

            private static string FieldOfNothing(Pair pair, int seed)
            {
                var line = new Line("n", 1, 2, default);
                try
                {
                    SetOwner(line, pair);
                    SetOwner(seed == 0 ? null : line, new Pair(5, Text("q", seed)));
                    return line.ToString();
                }
                catch (NullReferenceException)
                {
                    return "nothing there, " + line.Owner;
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetElement(Pair[] pairs, int index, Pair pair) => pairs[index] = pair;

            private static string Elements(Pair pair, int seed)
            {
                var pairs = new Pair[4];
                for (int index = 0; index < pairs.Length; index++) SetElement(pairs, index, new Pair(index + seed, Text("e", index)));
                SetElement(pairs, seed + 1, pair);
                return string.Join("|", pairs);
            }

            private static string ElementOutside(Pair pair, int seed)
            {
                var pairs = new Pair[2];
                SetElement(pairs, 1, pair);
                try
                {
                    SetElement(seed == 0 ? null : pairs, 2, pair);
                    return "stored";
                }
                catch (Exception exception) when (exception is NullReferenceException or IndexOutOfRangeException)
                {
                    return (exception is NullReferenceException ? "null " : "outside ") + pairs[1];
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetReference(ref Pair place, Pair pair) => place = pair;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetOut(out Holder holder, Pair pair, ref Pair previous)
            {
                holder = default;
                previous = pair;
                holder.Pair = pair;
            }

            private static string ThroughReferences(Pair pair, int seed)
            {
                var line = new Line("r", 1, null, default);
                var pairs = new Pair[2];
                SetReference(ref line.Owner, pair);
                SetReference(ref pairs[seed], new Pair(9, Text("s", seed)));
                SetOut(out var holder, line.Owner, ref line.Owner);
                return line.Owner + "|" + pairs[seed] + "|" + holder.Pair;
            }

            private static string Generic(Pair pair, int seed)
            {
                var pairs = new Box<Pair>();
                var prices = new Box<decimal>();
                var keyed = new Box<KeyValuePair<string, Pair>>();
                for (int index = 0; index < 5; index++)
                {
                    pairs.Add(new Pair(index, Text("g", index)));
                    prices.Add(index * 1.5m);
                    keyed.Add(new(Text("k", index), pair));
                }
                pairs.Set(pair);
                prices.Set(seed - 0.1m);
                keyed.Set(new("only", pairs[seed]));
                return pairs.Value + "|" + pairs[4] + "|" + prices.Value + "|" + prices[3] + "|" + keyed.Value.Key + keyed.Value.Value + "|" + keyed[2].Key;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string StoreThenRead(Line line, Pair pair, decimal price)
            {
                line.Owner = pair;
                line.Price = price;
                line.Owner.First++;
                line.Price += 1;
                return pair + ":" + price + ":" + line.Owner + ":" + line.Price;
            }

            private static string ReadAfterTheStore(Pair pair, int seed) => StoreThenRead(new Line("l", 0, 0, default), pair, seed + 0.5m);

            private static string Inside(Pair pair, int seed)
            {
                var holders = new Holder[2];
                holders[seed].Set(pair, new DateTime(2020 + seed, 1, 2));
                var holder = holders[seed];
                holder.Set(new Pair(1, "inner"), holder.When.AddDays(1));
                return holders[seed].Pair + "|" + holders[seed].When.Year + "|" + holder.Pair + "|" + holder.When.Day;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetBoth(Line line, Line other, Pair pair)
            {
                line.Owner = pair;
                other.Owner = pair;
            }

            private static string Twice(Pair pair, int seed)
            {
                var line = new Line("t", 0, null, default);
                var other = seed == 0 ? line : new Line("u", 0, null, default);
                SetBoth(line, other, pair);
                other.Owner.Second += "!";
                return line.Owner + "|" + other.Owner;
            }

            // The holder has lived through collections when the young string is stored in it.
            private static string Old(Pair pair, int seed)
            {
                var line = new Line(Text("old", seed), 0, null, default);
                s_kept.Add(line);
                Collect();
                SetOwner(line, new Pair(4, Text("young", seed)));
                Collect();
                SetElement(s_pairs, seed, new Pair(5, Text("element", seed)));
                Collect();
                return line.Owner + "|" + s_pairs[seed] + "|" + pair;
            }

            private static readonly Pair[] s_pairs = new Pair[2];

            private static void Collect()
            {
                object last = null;
                for (int index = 0; index < 200; index++) last = new object[] { last is null ? 1 : 2, Text("waste", index) };
                GC.Collect();
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void SetPadded(Line line, Padded[] all, Padded padded)
            {
                line.Padded = padded;
                all[0] = padded;
            }

            private static string WithPadding(int seed)
            {
                var line = new Line("w", 0, null, default);
                var all = new Padded[1];
                Dirty(all);
                SetPadded(line, all, new Padded { Small = 200, Large = -5L << 40, Last = (short)(seed - 1) });
                return line.Padded + "|" + line.Padded.Equals(all[0]) + "|" + all[0].Equals(new Padded { Small = 200, Large = -5L << 40, Last = (short)(seed - 1) });
            }

            private static unsafe void Dirty(Padded[] all)
            {
                fixed (Padded* first = all) new Span<byte>(first, sizeof(Padded)).Fill(0xCC);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Pair SetStatic(Pair pair)
            {
                var previous = Line.Latest;
                Line.Latest = pair;
                return previous;
            }

            private static string Static(Pair pair, int seed)
            {
                SetStatic(new Pair(1, Text("before", seed)));
                return SetStatic(pair) + "|" + Line.Latest;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string StoreWithFilter(Line line, Pair pair, int number)
            {
                try
                {
                    line.Owner = pair;
                    if (number == 0) throw new InvalidOperationException("no number");
                    return "kept " + line.Owner;
                }
                catch (InvalidOperationException) when (pair.First > 0 && line.Owner.Second == pair.Second)
                {
                    return "caught " + pair;
                }
            }

            private static string Filtered(Pair pair, int seed) => StoreWithFilter(new Line("f", 0, null, default), pair, seed);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string StoreOnOnePath(Line line, Pair pair, bool store)
            {
                if (store) line.Owner = pair;
                Collect();
                return line.Owner + "|" + pair.First;
            }

            private static string OnOnePath(Pair pair, int seed) =>
                StoreOnOnePath(new Line("o", 0, null, new Pair(1, "own")), pair, seed == 0) + StoreOnOnePath(new Line("o", 0, null, default), pair, seed == 1);
        }
        """;
}
