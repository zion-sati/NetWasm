// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Copies of methods that store to an argument they were passed: `comparer ??= EqualityComparer<T>.Default` in LINQ's
// SequenceEqual, Min and Max, MemoryExtensions' SequenceEqual and a user's helper, each called with no comparer, with
// EqualityComparer<string>.Default written out, and with a comparer of the caller's own. Then the shapes whose loads read
// more than one value: a path that stores another comparer first, a lambda that captures the argument, a store in a try
// whose catch reads the argument after a throw before the store, a loop that stores to the argument, an argument passed
// by reference, two arguments swapped in a loop, and the expression form `(p ??= X).M()`. At every preset against
// desktop.
public sealed class KnownArgumentStoreCompatibilityCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void StoredArgumentCopiesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "KnownArgumentStoreCompatibilityCorpus" + optimization,
            "NetWasm.Correctness.KnownArgumentStores",
            """
            using System;
            using System.Collections.Generic;
            using System.Linq;

            namespace NetWasm.Correctness.KnownArgumentStores;

            public sealed class Lengths : IEqualityComparer<string>, IComparer<string>
            {
                public bool Equals(string? left, string? right) => left?.Length == right?.Length;

                public int GetHashCode(string text) => text.Length;

                public int Compare(string? left, string? right) => (left?.Length ?? -1).CompareTo(right?.Length ?? -1);
            }

            public sealed class Throwing : IEqualityComparer<string>
            {
                public bool Equals(string? left, string? right) =>
                    left == "boom" ? throw new InvalidOperationException("compare") : left == right;

                public int GetHashCode(string text) => 0;
            }

            public static class EntryPoint
            {
                private static int _hash;

                private static void Mix(int value) => _hash = unchecked((_hash ^ value) * 16777619);

                private static void Mix(bool value) => Mix(value ? 1 : 0);

                private static int Count(string[] values, string sought, IEqualityComparer<string>? comparer = null)
                {
                    comparer ??= EqualityComparer<string>.Default;
                    var count = 0;
                    foreach (var value in values)
                    {
                        if (comparer.Equals(value, sought)) count++;
                    }
                    return count;
                }

                private static string Largest(string[] values, IComparer<string>? comparer = null)
                {
                    comparer ??= Comparer<string>.Default;
                    var largest = values[0];
                    foreach (var value in values)
                    {
                        if (comparer.Compare(value, largest) > 0) largest = value;
                    }
                    return largest;
                }

                private static int CountEither(string[] values, string sought, int mode, IEqualityComparer<string>? comparer = null)
                {
                    if (mode > 1) comparer = StringComparer.OrdinalIgnoreCase;
                    comparer ??= EqualityComparer<string>.Default;
                    var count = 0;
                    foreach (var value in values)
                    {
                        if (comparer.Equals(value, sought)) count++;
                    }
                    return count;
                }

                private static int Captured(string[] values, string sought, IEqualityComparer<string>? comparer = null)
                {
                    comparer ??= EqualityComparer<string>.Default;
                    return values.Count(value => comparer.Equals(value, sought));
                }

                private static int Guarded(string[] values, IEqualityComparer<string>? comparer)
                {
                    try
                    {
                        if (values.Length > 3) throw new InvalidOperationException("early");
                        comparer ??= new Throwing();
                        return comparer.Equals(values[0], values[1]) ? 1 : 2;
                    }
                    catch (InvalidOperationException)
                    {
                        return comparer is null ? -1 : comparer.GetHashCode("abc") + 10;
                    }
                }

                private static int Rotate(string[] values, IEqualityComparer<string>? comparer)
                {
                    var total = 0;
                    foreach (var value in values)
                    {
                        total = total * 7 + (comparer is null ? 1 : comparer.Equals(value, "a") ? 3 : 5);
                        comparer = new Lengths();
                    }
                    return total;
                }

                private static void Replace(ref IEqualityComparer<string>? slot) => slot = new Lengths();

                private static int Addressed(string[] values, IEqualityComparer<string>? comparer)
                {
                    if (values.Length > 4) Replace(ref comparer);
                    comparer ??= EqualityComparer<string>.Default;
                    return comparer.Equals(values[0], values[1]) ? 7 : 11;
                }

                private static int Swapped(IEqualityComparer<string>? first, IEqualityComparer<string>? second, int rounds)
                {
                    for (var round = 0; round < rounds; round++)
                    {
                        (first, second) = (second, first);
                    }
                    return (first is null ? 1 : 2) + (second is null ? 10 : 20) + (first?.Equals("ab", "cd") == true ? 100 : 0);
                }

                private static bool Expression(string left, string right, IEqualityComparer<string>? comparer = null) =>
                    (comparer ??= EqualityComparer<string>.Default).Equals(left, right);

                public static int Run(int input)
                {
                    _hash = unchecked((int)2166136261);
                    string[] values = ["a", "b" + input, "a", "c", input.ToString(), "bb" + input];
                    string[] same = ["a", "b" + input, "a", "c", input.ToString(), "bb" + input];
                    string[] upper = ["A", "B" + input, "A", "C", input.ToString(), "BB" + input];

                    Mix(values.SequenceEqual(same));
                    Mix(values.SequenceEqual(upper));
                    Mix(values.SequenceEqual(upper, StringComparer.OrdinalIgnoreCase));
                    Mix(values.SequenceEqual(same, EqualityComparer<string>.Default));
                    Mix(values.ToList().SequenceEqual(same.ToList()));
                    Mix(values.Select(static value => value).SequenceEqual(same));
                    Mix(values.Select(static value => value).SequenceEqual(upper, StringComparer.OrdinalIgnoreCase));
                    Mix(values.AsSpan().SequenceEqual(same, null));
                    Mix(values.AsSpan().SequenceEqual(upper, StringComparer.OrdinalIgnoreCase));
                    Mix(values.Min()!.Length * 100 + values.Max()!.Length);
                    Mix(values.Min(new Lengths())!.Length);

                    Mix(Count(values, "a"));
                    Mix(Count(values, "a", EqualityComparer<string>.Default));
                    Mix(Count(values, "B" + input, StringComparer.OrdinalIgnoreCase));
                    Mix(Count(values, "xx", new Lengths()));
                    Mix(Largest(values).Length);
                    Mix(Largest(values, Comparer<string>.Default).Length);
                    Mix(Largest(values, new Lengths()).Length);
                    Mix(CountEither(upper, "b" + input, input));
                    Mix(CountEither(values, "b" + input, input, new Lengths()));
                    Mix(Captured(values, "a"));
                    Mix(Captured(upper, "c", StringComparer.OrdinalIgnoreCase));
                    Mix(Guarded(["boom", "x"], null));
                    Mix(Guarded(["x", "x"], null));
                    Mix(Guarded(values, null));
                    Mix(Guarded(values, new Lengths()));
                    Mix(Guarded(["boom", "x"], new Throwing()));
                    Mix(Rotate(values, null));
                    Mix(Rotate(values, StringComparer.Ordinal));
                    Mix(Addressed(values, null));
                    Mix(Addressed(["a", "a"], null));
                    Mix(Swapped(null, new Lengths(), input));
                    Mix(Swapped(new Lengths(), null, input + 1));
                    Mix(Expression("a", "a"));
                    Mix(Expression("a", "A", StringComparer.OrdinalIgnoreCase));

                    try
                    {
                        Mix(Count(["boom", "x"], "x", new Throwing()));
                    }
                    catch (InvalidOperationException error)
                    {
                        Mix(error.Message.Length);
                    }

                    return _hash;
                }

                public static int Trace() => 0;
            }
            """,
            [0, 1, 2, 5])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
        });
}
