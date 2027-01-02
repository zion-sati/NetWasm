// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A foreach over a struct enumerator whose GetEnumerator and MoveNext inline: a null collection still throws where
// desktop .NET throws, before or after what the enumerator's constructor and type initializer do that the program can
// see; the null check that throw replaces covers only the reference it read, not a slot stored since; and enumerators
// the caller also copies, passes on, boxes, resets or walks from two places step as on desktop.
public sealed class StructCursorCompilationTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void StructCursorsWalkAndThrowAsOnDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("StructCursor" + optimization, "StructCursor", Source, [.. Enumerable.Range(0, 40)])
        {
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not FinalWasmOptimization.O0,
        });

    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;
        namespace StructCursor;

        public sealed class Bag
        {
            public int[] Items = [3, 1, 4, 1, 5, 9, 2, 6];
            public int Version;

            // Reads the bag before anything else.
            public Plain GetEnumerator() => new(this);

            // Its constructor counts before it reads the bag.
            public Counting Counted() => new(this);

            // Its type initializer runs before the constructor reads the bag.
            public Initialized Lazily() => new(this);

            // Its constructor takes the bag second, and stores the first argument's field first.
            public Second After(Bag first) => new(first, this);

            // Its constructor reads the bag only when asked.
            public Checked Maybe(bool read) => new(this, read);

            public struct Plain
            {
                private Bag _bag;
                private int _index;
                private (int Item, string? Name) _current;
                private readonly int _version;

                internal Plain(Bag bag)
                {
                    _bag = bag;
                    _index = 0;
                    _current = default;
                    _version = bag.Version;
                }

                public (int Item, string? Name) Current => _current;

                public bool MoveNext()
                {
                    var bag = _bag;
                    if (_version == bag.Version && (uint)_index < (uint)bag.Items.Length)
                    {
                        _current = (bag.Items[_index], _index % 2 == 0 ? "even" : null);
                        _index++;
                        return true;
                    }
                    if (_version != _bag.Version) Changed();
                    _index = _bag.Items.Length + 1;
                    _current = default;
                    return false;
                }

                public void Restart() => _index = 0;

                public void Leave() => _bag = null!;

                private static void Changed() => throw new InvalidOperationException();
            }

            public struct Counting
            {
                private readonly Bag _bag;
                private int _index;

                internal Counting(Bag bag)
                {
                    Log.Value = Log.Value * 10 + 1;
                    _bag = bag;
                    _index = bag.Version - 1;
                }

                public Counting GetEnumerator() => this;
                public int Current => _bag.Items[_index];
                public bool MoveNext() => ++_index < _bag.Items.Length;
            }

            public struct Initialized
            {
                private static readonly int Start;
                static Initialized()
                {
                    Log.Value = Log.Value * 10 + 2;
                    Start = -1;
                }

                private readonly Bag _bag;
                private int _index;

                internal Initialized(Bag bag)
                {
                    _bag = bag;
                    _index = bag.Version + Start;
                }

                public Initialized GetEnumerator() => this;
                public int Current => _bag.Items[_index];
                public bool MoveNext() => ++_index < _bag.Items.Length;
            }

            public struct Second
            {
                private readonly Bag _first;
                private readonly Bag _bag;
                private int _index;

                internal Second(Bag first, Bag bag)
                {
                    _first = first;
                    _bag = bag;
                    _index = bag.Version - 1;
                    _index += first.Version;
                }

                public Second GetEnumerator() => this;
                public int Current => _bag.Items[_index] + _first.Items[0];
                public bool MoveNext() => ++_index < _bag.Items.Length;
            }

            public struct Checked
            {
                private readonly Bag _bag;
                private int _index;

                internal Checked(Bag bag, bool read)
                {
                    _bag = bag;
                    _index = -1;
                    if (read) _index += bag.Version;
                }

                public Checked GetEnumerator() => this;
                public int Current => _bag.Items[_index];
                public bool MoveNext()
                {
                    Log.Value++;
                    return ++_index < _bag.Items.Length;
                }
            }
        }

        public static class Log
        {
            public static int Value;
        }

        public static class EntryPoint
        {
            public static int RunDesktop(int input) => Run(input);
            public static int Trace() => 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Plain(Bag bag)
            {
                var sum = 0;
                foreach (var (item, name) in bag) sum = sum * 7 + item + (name?.Length ?? 0);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Changed(Bag bag)
            {
                var sum = 0;
                try
                {
                    foreach (var (item, _) in bag)
                    {
                        sum = sum * 7 + item;
                        if (item == 5) bag.Version++;
                    }
                }
                catch (InvalidOperationException)
                {
                    return -sum;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Counted(Bag bag)
            {
                var sum = 0;
                foreach (var item in bag.Counted()) sum = sum * 7 + item;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Lazily(Bag bag)
            {
                var sum = 0;
                foreach (var item in bag.Lazily()) sum = sum * 7 + item;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int After(Bag bag, Bag first)
            {
                var sum = 0;
                foreach (var item in bag.After(first)) sum = sum * 7 + item;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Maybe(Bag bag, bool read)
            {
                var sum = 0;
                foreach (var item in bag.Maybe(read)) sum = sum * 7 + item;
                return sum;
            }

            // The local outlives the walk: walked from two loops, restarted, and copied half way.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Twice(Bag bag)
            {
                var cursor = bag.GetEnumerator();
                var sum = 0;
                while (cursor.MoveNext())
                {
                    sum = sum * 7 + cursor.Current.Item;
                    if (cursor.Current.Item == 4) break;
                }
                var copy = cursor;
                while (cursor.MoveNext()) sum = sum * 3 + cursor.Current.Item;
                cursor.Restart();
                cursor.MoveNext();
                copy.MoveNext();
                return sum * 100 + cursor.Current.Item * 10 + copy.Current.Item;
            }

            // The cursor drops its bag inside the loop, so the next step throws.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Leaves(Bag bag)
            {
                var cursor = bag.GetEnumerator();
                var steps = 0;
                try
                {
                    while (cursor.MoveNext())
                    {
                        steps++;
                        if (cursor.Current.Item == 4) cursor.Leave();
                    }
                }
                catch (NullReferenceException)
                {
                    return 100 + steps + bag.Version;
                }
                return steps;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Step(ref Bag.Plain cursor) => cursor.MoveNext();

            // A call takes the local's address in the loop as well.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Passed(Bag bag)
            {
                var cursor = bag.GetEnumerator();
                var sum = 0;
                while (cursor.MoveNext())
                {
                    sum = sum * 7 + cursor.Current.Item;
                    if (!Step(ref cursor)) break;
                    sum += cursor.Current.Item * 100;
                }
                return sum;
            }

            // The local and what it was copied to part where one is stored again: the other still holds the bag read.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Copies(Bag bag, Bag other)
            {
                var kept = bag;
                var version = bag.Version;
                bag = other;
                var total = kept.Items.Length + version;
                return total + bag.Items.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Exchanged(Bag bag, Bag other)
            {
                var kept = bag;
                kept = other;
                var version = bag.Version;
                return kept.Items.Length + version;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int List(List<int> values)
            {
                var sum = 0;
                foreach (var value in values) sum = sum * 31 + value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Set(HashSet<string> values)
            {
                var sum = 0;
                foreach (var value in values) sum = sum * 31 + value.Length;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Map(Dictionary<string, long> values)
            {
                var sum = 0;
                foreach (var (key, value) in values) sum = sum * 31 + key.Length + (int)value;
                foreach (var key in values.Keys) sum = sum * 31 + key.Length;
                foreach (var value in values.Values) sum = sum * 31 + (int)value;
                return sum;
            }

            public static int Run(int input)
            {
                Log.Value = 0;
                var bag = input % 2 == 0 ? new Bag { Version = input / 20 } : null!;
                var full = new Bag();
                int result;
                try
                {
                    result = (input / 2) switch
                    {
                        0 or 10 => Plain(bag),
                        1 => Changed(bag),
                        2 => Counted(bag),
                        3 => Lazily(bag),
                        4 => After(bag, full),
                        5 => After(full, bag),
                        6 => Maybe(bag, read: true),
                        7 => Maybe(bag, read: false),
                        8 => Twice(bag),
                        9 => Leaves(bag),
                        11 => Passed(bag),
                        12 => Copies(bag, full),
                        13 => Copies(full, bag),
                        14 => Exchanged(bag, full),
                        15 => Exchanged(full, bag),
                        16 => List(bag is null ? null! : [.. bag.Items]),
                        17 => Set(bag is null ? null! : ["a", "bcd", "ef"]),
                        18 => Map(bag is null ? null! : new() { ["a"] = 5, ["bcd"] = 7, ["ef"] = 11 }),
                        _ => List([]),
                    };
                }
                catch (NullReferenceException)
                {
                    result = -1000;
                }
                return result * 100 + Log.Value;
            }
        }
        """;
}
