// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A call whose argument's declared type answers the type tests the callee makes reaches a copy with the answers. The value
// can still be null, and only the tests its type decides are fixed: LINQ over null, an array, a List, a key collection, a
// set and an iterator, an element type reached by variance, a boxed value and a nullable one, a callee that stores its
// argument, tests it twice, tests it in a handler, passes it round a recursion or on to another test, and a class with
// sealed and open subclasses, at every preset against desktop.
public sealed class DeclaredTypeCopyCompatibilityCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void CopiesMatchDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new(
            "DeclaredTypeCopyCompatibilityCorpus" + optimization,
            "NetWasm.Correctness.DeclaredTypeCopies",
            """
            using System;
            using System.Collections.Generic;
            using System.Linq;

            namespace NetWasm.Correctness.DeclaredTypeCopies;

            public interface IMarked { int Mark { get; } }

            public class Animal { public virtual int Legs => 4; }
            public class Dog : Animal { }
            public sealed class Puppy : Dog, IMarked { public int Mark => 3; }
            public sealed class Bird : Animal { public override int Legs => 2; }

            public static class EntryPoint
            {
                private static int _hash;

                private static void Mix(int value) => _hash = unchecked((_hash ^ value) * 16777619);

                private static void Mix(string? text) { if (text is null) Mix(-1); else foreach (var c in text) Mix(c); }

                private static void Mix<T>(T[] values)
                {
                    Mix(values.Length);
                    foreach (var value in values) Mix(value is null ? -1 : value is string text ? text.Length : value.GetHashCode());
                }

                private static void Try(Func<int> action)
                {
                    try { Mix(action()); }
                    catch (ArgumentNullException error) { Mix(-40); Mix(error.ParamName); }
                    catch (NullReferenceException) { Mix(-41); }
                }

                private static IEnumerable<int> Some(int count)
                {
                    for (var index = 0; index < count; index++) yield return index * 7;
                }

                private static int Kind(IEnumerable<object>? source) =>
                    source is ICollection<object> items ? items.Count : source is IList<string> ? -2 : source is null ? -3 : -4;

                private static int Legs(Animal? animal) => animal is Dog dog ? dog.Legs * 10 : animal is IMarked marked ? marked.Mark : animal is null ? -1 : animal.Legs;

                private static int Boxed(object? value) => value is int number ? number : value is IComparable ? 100 : value is null ? -5 : 200;

                private static int Stored(IEnumerable<int>? source, IEnumerable<int> other)
                {
                    var before = source is ICollection<int>;
                    source ??= other;
                    return (before ? 1000 : 0) + (source is ICollection<int> items ? items.Count : 500);
                }

                private static int Handled(IEnumerable<int>? source, int divisor)
                {
                    try
                    {
                        if (source is ICollection<int> items) return items.Count / divisor;
                        return source!.GetHashCode() * 0 - 1;
                    }
                    catch (DivideByZeroException) when (source is ICollection<int>)
                    {
                        return source is List<int> ? -20 : -21;
                    }
                    catch (NullReferenceException)
                    {
                        return source is null ? -22 : -23;
                    }
                }

                private static int Round(IEnumerable<int>? source, int depth) =>
                    depth == 0 ? source is ICollection<int> ? 1 : source is null ? 2 : 3 : Back(source, depth - 1) * 3;

                private static int Back(IEnumerable<int>? source, int depth) => source is IList<int> ? 40 + Round(source, depth) : Round(source, depth);

                private static int NullOnly(ICollection<int>? source)
                {
                    if (source is IEnumerable<int> items)
                    {
                        var total = 0;
                        foreach (var item in items) total += item;
                        return total;
                    }
                    return Round(source, 2) + (source is null ? 7 : 9);
                }

                // The loop starts the method, so its null path leads back to the method's entry.
                private static int Again(IEnumerable<int>? source, int[] left)
                {
                    do { Mix(source is null ? 1 : source.Count()); if (--left[0] < 0) return -30; }
                    while (source is not ICollection<int>);
                    return 30;
                }

                public static int Run(int input)
                {
                    _hash = unchecked((int)2166136261);
                    int[] array = [input, 2, 3];
                    var list = new List<int>(array) { 9 };
                    var map = new Dictionary<int, string?> { [input] = "a", [5] = null };
                    var set = new HashSet<int>(array);
                    int[]? noArray = input == 0 ? array : null;
                    List<int>? noList = input == 0 ? list : null;
                    HashSet<int>? noSet = input == 0 ? set : null;
                    for (var round = 0; round < 2; round++)
                    {
                        Mix(array.AsEnumerable().ToArray());
                        Mix(Enumerable.ToArray(list));
                        Mix(map.Keys.ToArray());
                        Mix(map.Values.ToArray());
                        Mix(set.ToArray());
                        Mix(Some(input).ToArray());
                        Mix(set.Where(static value => value > 2).ToArray());
                        Mix(map.ToDictionary().Count);
                        Mix(set.ToList().Count + set.Count() + map.Keys.First() + Enumerable.Count(list));
                        Try(() => noSet!.ToArray().Length);
                        Try(() => Enumerable.ToArray(noList!).Length);
                        Try(() => noArray!.ToList().Count);
                        Try(() => noSet!.Count());
                        Try(() => noSet!.ToHashSet().Count);
                        List<string> names = ["x", "yy"];
                        Mix(Kind(names)); Mix(Kind(names.ToArray())); Mix(Kind(new Queue<string>(names))); Mix(Kind(null)); Mix(Kind(Some(2).Select(static value => (object)value)));
                        Dog dog = round == 0 ? new Dog() : new Puppy();
                        Bird? bird = round == 0 ? new Bird() : null;
                        Mix(Legs(dog)); Mix(Legs(bird)); Mix(Legs((Dog?)null)); Mix(Legs(round == 0 ? new Animal() : new Puppy()));
                        int? some = round == 0 ? input : null;
                        Mix(Boxed(input)); Mix(Boxed(some)); Mix(Boxed(names)); Mix(Boxed("text")); Mix(Boxed(2.5));
                        Mix(Stored(list, set)); Mix(Stored(noList, set)); Mix(Stored(noSet, Some(1))); Mix(Stored(Some(2), list));
                        Mix(Handled(list, 0)); Mix(Handled(list, 2)); Mix(Handled(set, 0)); Mix(Handled(noList, 1)); Mix(Handled(noSet, 0)); Mix(Handled(Some(1), 1));
                        Mix(Round(list, 3)); Mix(Round(set, 3)); Mix(Round(noSet, 4)); Mix(Round(Some(1), 5));
                        Mix(Again(list, [2])); Mix(Again(set, [2])); Mix(Again(noSet, [2])); Mix(Again(Some(3), [2]));
                        Mix(NullOnly(list)); Mix(NullOnly(noList)); Mix(NullOnly(noSet));
                    }
                    return _hash;
                }

                public static int Trace() => 0;
            }
            """,
            [3, 6])
        {
            Optimization = optimization,
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = optimization != FinalWasmOptimization.None,
        });
}
