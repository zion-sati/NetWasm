// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Methods of an object that answer through an argument passed by reference, against desktop .NET: the collections' Try methods
// and a program's own, found and not, on a null object and with a null key, written twice, written before a throw or not at all,
// into the local that also holds the key, into a field and an element, with two answers, and overridden.
public sealed class OutArgumentCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AnswersThroughAnAddressMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("OutArgument", "NetWasm.Correctness.OutArgument", Source, [.. Enumerable.Range(0, 5)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    internal const string Source = """
        #nullable disable
        using System;
        using System.Collections.Concurrent;
        using System.Collections.Generic;
        using System.Globalization;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.OutArgument;

        public struct Entry
        {
            public int Number;
            public string Name;
        }

        public sealed class Picky(int bad) : IEqualityComparer<int>
        {
            public bool Equals(int left, int right) => left == right;
            public int GetHashCode(int value) => value == bad ? throw new InvalidOperationException("picky") : value;
        }

        public class Store(int limit)
        {
            public int Asked;
            public int Kept = 1;

            // Passes itself on before it touches a field of its own.
            public bool TryFind(int key, out int value)
            {
                if (Knows(key)) { value = key * 3; return true; }
                value = -1;
                return false;
            }

            public bool Knows(int key) => key % 3 != 0 && Limit(key);
            private bool Limit(int key) { Asked++; return key < limit; }

            // Written, then written again after a call that may throw.
            public bool TryTwice(int key, out int value)
            {
                value = 100;
                if (Check(key)) { value = 200 + key; return true; }
                return false;
            }

            // Not written where the call throws.
            public bool TryLate(int key, out int value)
            {
                var known = Check(key);
                value = known ? key : -key;
                return known;
            }

            private bool Check(int key) => key == limit ? throw new ArgumentOutOfRangeException(nameof(key)) : key < limit;

            // Reads what the caller holds, and changes it.
            public bool TryAdd(int key, ref int sum)
            {
                if (!Knows(key)) return false;
                sum = sum * 2 + key;
                return sum > 50;
            }

            public bool TryOpen(int key, out int value) => Open(key, out value);
            protected virtual bool Open(int key, out int value) { value = key + Kept; return key > 2; }
        }

        public sealed class Doubled(int limit) : Store(limit)
        {
            protected override bool Open(int key, out int value) { value = key * 2; return key > 1; }
        }

        public static class EntryPoint
        {
            private static int s_field;
            private static int s_evaluated;

            public static int Trace() => 0;

            public static int Run(int input)
            {
                var hash = 17;
                foreach (var character in Text(input)) hash = unchecked(hash * 31 + character);
                return hash;
            }

            public static string Text(int input)
            {
                var text = "";
                for (var kind = 0; kind < 22; kind++) text += Outcome(kind, input) + ";";
                return text;
            }

            private static string Outcome(int kind, int input)
            {
                s_evaluated = 0;
                try { return Answer(kind, input) + "/" + s_evaluated.ToString(CultureInfo.InvariantCulture); }
                catch (NullReferenceException) { return "null" + s_evaluated.ToString(CultureInfo.InvariantCulture); }
                catch (ArgumentNullException) { return "key" + s_evaluated.ToString(CultureInfo.InvariantCulture); }
                catch (ArgumentOutOfRangeException) { return "range" + s_evaluated.ToString(CultureInfo.InvariantCulture); }
                catch (InvalidOperationException) { return "picky" + s_evaluated.ToString(CultureInfo.InvariantCulture); }
            }

            private static long Answer(int kind, int input) => kind switch
            {
                0 => Numbers(Map(input), [0, 1, 2, 5, 9, 40, -1]),
                1 => Numbers(null, [1]),
                2 => Numbers(null, []),
                3 => Strings(Names(input), ["a", "bb", "ccc", "dddd", "none"]),
                4 => Strings(Names(input), ["a", null]),
                5 => Strings(null, [null]),
                6 => Structs(input),
                7 => Chain(Map(input), input),
                8 => Places(Map(input), input),
                9 => Kept(new Dictionary<int, int>(new Picky(3)) { [1] = 10, [2] = 20 }, [1, 3, 2, 3]),
                10 => Kept(null, [1, 2]),
                11 => Found(new Store(input * 2), 9),
                12 => Found(null, input),
                13 => Twice(new Store(input), 5),
                14 => Late(new Store(input), 5),
                15 => Sums(new Store(input * 3), 12),
                16 => Opened(new Store(1), 5) * 1000 + Opened(new Doubled(1), 5),
                17 => Queues(input),
                18 => Ordered(input),
                19 => Shared(input),
                20 => Finally(input == 2 ? null : Map(input), input),
                _ => Found(new Store(4), 3) + Counted(Map(input), input),
            };

            private static Dictionary<int, int> Map(int input)
            {
                var map = new Dictionary<int, int>();
                for (var i = 0; i < input * 3; i++) map.Add(i, i * 7 + 1);
                return map;
            }

            private static Dictionary<string, int> Names(int input)
            {
                var map = new Dictionary<string, int>();
                foreach (var name in new[] { "a", "bb", "ccc", "dddd", "e" }[..input]) map.Add(name, name.Length * 11);
                return map;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Next(int value) { s_evaluated++; return value; }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Numbers(Dictionary<int, int> map, int[] keys)
            {
                long sum = 0;
                foreach (var key in keys)
                {
                    if (map.TryGetValue(Next(key), out var value)) sum = sum * 5 + value;
                    else sum -= value + 1;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Strings(Dictionary<string, int> map, string[] keys)
            {
                long sum = 0;
                foreach (var key in keys)
                {
                    s_evaluated++;
                    if (map.TryGetValue(key, out var value)) sum = sum * 5 + value;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Structs(int input)
            {
                var map = new Dictionary<int, Entry> { [1] = new() { Number = 5, Name = "five" }, [input] = new() { Number = input, Name = "in" } };
                long sum = 0;
                for (var key = 0; key < 5; key++)
                {
                    var found = map.TryGetValue(key, out var entry);
                    sum = sum * 3 + (found ? entry.Name.Length + entry.Number : entry.Name == null ? 1 : 100);
                }
                return sum;
            }

            // The local that holds the key takes the answer.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Chain(Dictionary<int, int> map, int at)
            {
                var steps = 0;
                while (map.TryGetValue(at, out at)) steps++;
                return steps * 100 + at;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Places(Dictionary<int, int> map, int input)
            {
                var values = new int[] { 9, 9, 9 };
                var found = map.TryGetValue(input, out s_field) | map.TryGetValue(input * 4, out values[1]);
                return s_field * 1000 + values[1] * 10 + values[2] + (found ? 1 : 0);
            }

            // What the local held before a call that throws stays.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Kept(Dictionary<int, int> map, int[] keys)
            {
                var value = 77;
                long sum = 0;
                foreach (var key in keys)
                {
                    try { if (map.TryGetValue(key, out value)) sum += value; else sum -= 1; }
                    catch (InvalidOperationException) { sum = sum * 2 + value; }
                    catch (NullReferenceException) { sum = sum * 3 + value; }
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Found(Store store, int count)
            {
                long sum = 0;
                for (var key = 0; key < count; key++)
                {
                    if (store.TryFind(Next(key), out var value)) sum += value;
                    else sum = sum * 2 + value;
                }
                return sum * 100 + store.Asked;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Twice(Store store, int count)
            {
                long sum = 0;
                var value = 5;
                for (var key = 0; key < count; key++)
                {
                    try { if (store.TryTwice(key, out value)) sum++; }
                    catch (ArgumentOutOfRangeException) { sum += value * 1000; }
                    sum += value;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Late(Store store, int count)
            {
                long sum = 0;
                var value = 5;
                for (var key = 0; key < count; key++)
                {
                    try { if (store.TryLate(key, out value)) sum++; }
                    catch (ArgumentOutOfRangeException) { sum += value * 1000; }
                    sum += value;
                }
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Sums(Store store, int count)
            {
                var sum = 1;
                var large = 0;
                for (var key = 0; key < count; key++) if (store.TryAdd(key, ref sum)) large++;
                return sum * 100L + large;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Opened(Store store, int count)
            {
                long sum = 0;
                for (var key = 0; key < count; key++) if (store.TryOpen(key, out var value)) sum = sum * 3 + value;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Queues(int input)
            {
                var queue = new Queue<string>();
                var stack = new Stack<long>();
                for (var i = 0; i < input; i++) { queue.Enqueue(new string('q', i)); stack.Push(i * 5L); }
                long sum = 0;
                if (queue.TryPeek(out var first)) sum += first.Length + 1;
                while (queue.TryDequeue(out var text)) sum = sum * 3 + text.Length;
                while (stack.TryPop(out var number)) sum = sum * 3 + number;
                return stack.TryPeek(out var last) ? -1 : sum + last;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Ordered(int input)
            {
                var queue = new PriorityQueue<string, int>();
                var sorted = new SortedDictionary<int, string>();
                for (var i = 0; i < input; i++) { queue.Enqueue(new string('p', i), (i * 5) % 7); sorted[(i * 3) % 5] = new string('s', i); }
                long sum = 0;
                while (queue.TryDequeue(out var text, out var priority)) sum = sum * 3 + text.Length * 10 + priority;
                for (var key = 0; key < 5; key++) if (sorted.TryGetValue(key, out var text)) sum = sum * 3 + text.Length;
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Shared(int input)
            {
                var map = new ConcurrentDictionary<string, int>();
                var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                for (var i = 0; i < input; i++) { map[new string('c', i)] = i + 1; set.Add(new string('C', i)); }
                long sum = 0;
                for (var i = 0; i < 6; i++)
                {
                    var key = new string('c', i);
                    if (map.TryGetValue(key, out var value)) sum = sum * 3 + value;
                    if (map.TryRemove(key, out var removed)) sum = sum * 3 + removed;
                    if (set.TryGetValue(key, out var held)) sum = sum * 3 + held.Length + (held.StartsWith('C') ? 1 : 0);
                }
                return sum + map.Count;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long Finally(Dictionary<int, int> map, int key)
            {
                var value = 3;
                try { return map.TryGetValue(Next(key), out value) ? value : -value; }
                finally { s_evaluated += value * 10; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Counted(Dictionary<int, int> map, int input)
            {
                var count = 0;
                for (var i = 0; i < 20 && map.TryGetValue(i, out var value) && value < 60 * input; i++) count += value;
                return count;
            }
        }
        """;
}
