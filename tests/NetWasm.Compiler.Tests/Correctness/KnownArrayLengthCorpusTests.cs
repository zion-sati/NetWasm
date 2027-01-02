// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Arrays whose length the compiler knows, against desktop .NET: Array.Empty<T>(), which is one object for each T whatever is
// read of it, a type's own readonly arrays, one a static constructor reads before it stores it, one it stores twice, one it
// stores in another instantiation of its type, and one that a path makes and another is given. Methods that test for an
// empty array are inlined into callers that pass one. The levels are named, as None and O0 fold nothing of it.
public sealed class KnownArrayLengthCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void ArraysOfAKnownLengthMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("KnownArrayLengths", "NetWasm.Correctness.KnownArrayLengths", Source, [.. Enumerable.Range(0, 27)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
            // As the SDK sets it.
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.KnownArrayLengths;

        public static class Tables
        {
            public static readonly int[] None = new int[0];
            public static readonly string[] Names = new string[4];
            public static readonly long Seed = 5;
            public static readonly byte[] Late = Make(3);

            private static byte[] Make(int length) => new byte[length + Names.Length];
        }

        // The constructor reads the field before it stores it, then stores it again.
        public static class Reread
        {
            public static readonly string Before;
            public static readonly int[] Items;

            static Reread()
            {
                Before = EntryPoint.LengthOf(static () => Items);
                Items = new int[2];
                Before += EntryPoint.LengthOf(static () => Items);
            }
        }

        public static class Twice
        {
            public static readonly int[] Items;

            static Twice()
            {
                Items = new int[2];
                if (EntryPoint.Yes) Items = new int[6];
            }
        }

        public static class PerType<T>
        {
            public static readonly T[] Items = new T[3];
            public static int[] Written = new int[1];
        }

        // Each instantiation's constructor stores the field of one of them: Handed<string>.Items stays null.
        public static class Handed<T>
        {
            public static readonly int[] Items;

            static Handed() => Handed<int>.Items = new int[64];
        }

        // The store in Shared<int> runs that type's constructor before this type has its own array.
        public static class Shared<T>
        {
            public static readonly int[] Items;

            static Shared()
            {
                Shared<int>.Items = new int[64];
                Items = new int[2];
            }
        }

        public static class Refused
        {
            public static readonly int[] Items = new int[EntryPoint.Minus];
        }

        public static class EntryPoint
        {
            public static bool Yes { [MethodImpl(MethodImplOptions.NoInlining)] get => true; }

            public static int Minus { [MethodImpl(MethodImplOptions.NoInlining)] get => -1; }

            public static string LengthOf(Func<int[]> items)
            {
                try
                {
                    return items().Length + ";";
                }
                catch (NullReferenceException)
                {
                    return "null;";
                }
            }

            public static int Trace() => 0;

            public static int Run(int input)
            {
                string text;
                try
                {
                    text = Case(input);
                }
                catch (Exception exception)
                {
                    text = Name(exception);
                }

                var hash = 17;
                foreach (var character in text) hash = unchecked(hash * 31 + character);
                return hash;
            }

            private static string Name(Exception exception) => exception switch
            {
                IndexOutOfRangeException => "outside",
                // Desktop wraps what a static constructor throws; NetWasm throws it as it is (docs/spec-deviations.md).
                TypeInitializationException { InnerException: OverflowException } or OverflowException => "refused",
                ArgumentOutOfRangeException => "argument",
                NullReferenceException => "nothing to read",
                _ => "another",
            };

            private static string Case(int input) => input switch
            {
                0 => Same<int>() + " " + Same<string>() + " " + Same<List<int>>(),
                1 => ReferenceEquals(Array.Empty<object>(), (object)Array.Empty<string>()) + " " + ReferenceEquals(Array.Empty<int>(), Tables.None),
                2 => Total(Array.Empty<int>()) + " " + Total([1, 2, 3]) + " " + Total(null),
                3 => Total(Tables.None) + " " + Tables.None.Length + " " + Tables.Names.Length + " " + Tables.Seed + " " + Tables.Late.Length,
                4 => Joined(Array.Empty<string>()) + Joined(Tables.Names) + Joined(["a"]),
                5 => Reread.Before + Reread.Items.Length,
                6 => Twice.Items.Length + " " + Total(Twice.Items),
                7 => PerType<int>.Items.Length + " " + PerType<string>.Items.Length + " " + ReferenceEquals(PerType<string>.Items, PerType<object>.Items),
                8 => Rewritten(),
                9 => Refused.Items.Length.ToString(),
                10 => Either(true) + " " + Either(false),
                11 => First(Array.Empty<int>()),
                12 => First(Tables.None) + First([7]),
                13 => string.Join(',', Enumerable.Range(3, 0).Where(static item => item > 1)) + "|" + string.Join(',', Enumerable.Range(3, 2).Where(static item => item > 3)),
                14 => Count(0) + " " + Count(4) + " " + Thrown(-1),
                15 => string.Join(',', Array.Empty<int>().Select(static item => item + 1).Concat([4])),
                16 => Loop(Tables.Names) + " " + Loop(new string[0]),
                17 => Resized(),
                18 => Made(0) + " " + Made(3) + " " + Thrown(-2),
                19 => Swapped(),
                20 => new List<int>().ToArray().Length + " " + ReferenceEquals(new List<int>().ToArray(), Array.Empty<int>()),
                21 => Array.Empty<int>().LongLength + " " + Array.Empty<int>().Rank + " " + Array.Empty<int>().GetLength(0) + " " + Array.Empty<int>().GetUpperBound(0),
                22 => Array.IndexOf(Array.Empty<int>(), 1) + " " + Array.Empty<int>().AsSpan().Length + " " + Array.Empty<int>().Any(),
                23 => Jagged(),
                24 => LengthOf(static () => Handed<string>.Items) + LengthOf(static () => Handed<int>.Items) + LengthOf(static () => Handed<long>.Items),
                25 => Handed<object>.Items.Length.ToString(),
                _ => LengthOf(static () => Shared<string>.Items) + LengthOf(static () => Shared<int>.Items) + Total(Shared<byte>.Items),
            };

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Same<T>() => ReferenceEquals(Array.Empty<T>(), Array.Empty<T>()) && Array.Empty<T>().Length == 0 && Array.Empty<T>().GetType() == typeof(T[]);

            private static string Total(int[] items)
            {
                if (items == null) return "none";
                if (items.Length == 0) return "empty";
                var total = 0;
                foreach (var item in items) total += item;
                return total + " of " + items.Length;
            }

            private static string Joined(string[] items)
            {
                var text = "[";
                for (var at = 0; at < items.Length; at++) text += (items[at] ?? "-") + (at == items.Length - 1 ? "" : ",");
                return text + "]";
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Rewritten()
            {
                var before = PerType<long>.Written.Length;
                PerType<long>.Written = new int[9];
                return before + " " + PerType<long>.Written.Length + " " + PerType<int>.Written.Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Either(bool empty)
            {
                var items = empty ? Array.Empty<int>() : new int[5];
                items = items.Length == 0 ? items : Tables.None;
                return items.Length + (empty ? 0 : 10);
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string First(int[] items) => "first " + items[0];

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Count(int count)
            {
                var sum = 0;
                foreach (var item in count == 0 ? Array.Empty<int>() : Enumerable.Range(0, count)) sum += item + 1;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Made(int length) => Total(new int[length]) + (new int[2].Length + new string[length].Length);

            private static string Thrown(int length)
            {
                try
                {
                    return length == -1 ? Enumerable.Range(0, length).Count().ToString() : Made(length);
                }
                catch (Exception exception)
                {
                    return Name(exception);
                }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Loop(string[] items)
            {
                var seen = 0;
                foreach (var item in items) seen += item == null ? 1 : 100;
                foreach (var item in Array.Empty<string>()) seen += 1000 + item.Length;
                return seen;
            }

            // Array.Resize puts another array in the local.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Resized()
            {
                var items = Array.Empty<int>();
                var before = items.Length;
                Array.Resize(ref items, 4);
                var fixedOnes = new int[2];
                Array.Resize(ref fixedOnes, 5);
                return before + " " + items.Length + " " + fixedOnes.Length + " " + Array.Empty<int>().Length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Swapped()
            {
                var (one, other) = (Array.Empty<int>(), new int[2]);
                var text = "";
                for (var turn = 0; turn < 3; turn++)
                {
                    text += one.Length + "" + other.Length + ",";
                    (one, other) = (other, one);
                }

                return text;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Jagged()
            {
                var rows = new int[3][];
                rows[1] = Array.Empty<int>();
                rows[2] = new int[2];
                var text = rows.Length + ":";
                foreach (var row in rows) text += (row == null ? "null" : row.Length.ToString()) + ",";
                return text;
            }
        }
        """;
}
