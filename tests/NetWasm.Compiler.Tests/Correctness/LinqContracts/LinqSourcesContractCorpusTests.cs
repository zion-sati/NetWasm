// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.LinqContracts;

// What a query can read: arrays of the element, of another type with its layout and of a derived type, List and types
// made from it, collections of the framework, and ones of the program that log how they are read.
public sealed class LinqSourcesContractCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void AQueryReadsEachKindOfSourceAsDesktopDoes() => runner.Run(LinqContractFixture.Create("Sources", Cases()));

    private static readonly LinqPart[] Kinds =
    [
        new("EmptyArray", "Array.Empty<int>()"),
        new("NewEmptyArray", "new int[0]"),
        new("EmptyList", "new List<int>()"),
        new("EmptyIterator", "Iterate.Plain([])"),
        new("UnsignedArray", "(int[])(object)new uint[] { 1, 7, 4000000000 }"),
        new("ListWithRoom", "new List<int>(20) { 1, 7, 8 }"),
        new("Derived", "new Derived { 1, 7, 8 }"),
        new("Hiding", "new Hiding { 1, 7, 8 }"),
        new("Reimplementing", "new Reimplementing { 1, 7, 8 }"),
        new("Collection", "new Collection<int> { 1, 7, 8 }"),
        new("ReadOnly", "new ReadOnlyCollection<int>([1, 7, 8])"),
        new("Segment", "new ArraySegment<int>([1, 7, 8, 9], 1, 2)"),
        new("Set", "new HashSet<int> { 1, 7, 8 }"),
        new("Queue", "new Queue<int>([1, 7, 8])"),
        new("Stack", "new Stack<int>([1, 7, 8])"),
        new("Linked", "new LinkedList<int>([1, 7, 8])"),
        new("Values", "new Dictionary<int, int> { [1] = 7, [2] = 8 }.Values"),
        new("Range", "Enumerable.Range(5, 4)"),
        new("Repeat", "Enumerable.Repeat(7, 3)"),
        new("Struct", "new Pair(7, 8)"),
        new("CountsItself", "new CountsItself(1, 7, 8)"),
        new("Indexed", "new Indexed(1, 7, 8)"),
    ];

    private static string Cases()
    {
        var chains = LinqParts.Chains.Where(static chain => chain.Name is "" or "Where" or "Select" or "WhereSelect" or "Take" or "Skip" or "SelectMany").ToArray();
        var cases =
            from kind in Kinds
            from chain in chains
            from end in LinqParts.Ends
            select $$"""
                    public static void {{kind.Name}}{{chain.Name}}{{end.Name}}() { {{end.Put(chain.Put($"((IEnumerable<int>){kind.Text})"))}} }
                """;
        return $$"""
            using System;
            using System.Collections;
            using System.Collections.Generic;
            using System.Collections.ObjectModel;
            using System.Linq;

            namespace NetWasm.Correctness.LinqContracts.Sources;

            public class Derived : List<int>
            {
            }

            // Its own GetEnumerator is not the interface's.
            public sealed class Hiding : List<int>
            {
                public new IEnumerator<int> GetEnumerator() => throw new Stop(1);
            }

            // Its GetEnumerator is.
            public sealed class Reimplementing : List<int>, IEnumerable<int>
            {
                IEnumerator<int> IEnumerable<int>.GetEnumerator() => new Tracked(40, 41).GetEnumerator();
                IEnumerator IEnumerable.GetEnumerator() => throw new Stop(2);
            }

            public readonly struct Pair(int first, int second) : IEnumerable<int>
            {
                public IEnumerator<int> GetEnumerator()
                {
                    yield return first;
                    yield return second;
                }

                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            }

            // A collection that logs its count and copies, and counts more than it holds.
            public class CountsItself(params int[] values) : ICollection<int>
            {
                public int Count { get { Log.Step(100); return values.Length + 1; } }
                public bool IsReadOnly => true;
                public void Add(int item) => throw new NotSupportedException();
                public void Clear() => throw new NotSupportedException();
                public bool Contains(int item) => throw new NotSupportedException();
                public bool Remove(int item) => throw new NotSupportedException();
                public void CopyTo(int[] array, int index) { Log.Step(101); values.CopyTo(array, index); }
                public IEnumerator<int> GetEnumerator() => new Tracked(values).GetEnumerator();
                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            }

            public sealed class Indexed(params int[] values) : IList<int>
            {
                public int this[int index] { get { Log.Step(200 + index); return values[index]; } set => throw new NotSupportedException(); }
                public int Count { get { Log.Step(100); return values.Length; } }
                public bool IsReadOnly => true;
                public void Add(int item) => throw new NotSupportedException();
                public void Clear() => throw new NotSupportedException();
                public bool Contains(int item) => throw new NotSupportedException();
                public bool Remove(int item) => throw new NotSupportedException();
                public int IndexOf(int item) => throw new NotSupportedException();
                public void Insert(int index, int item) => throw new NotSupportedException();
                public void RemoveAt(int index) => throw new NotSupportedException();
                public void CopyTo(int[] array, int index) { Log.Step(101); values.CopyTo(array, index); }
                public IEnumerator<int> GetEnumerator() => new Tracked(values).GetEnumerator();
                IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
            }

            public static class Cases
            {
                private const int limit = 4;

            {{string.Join("\n", cases)}}

                public static void UnsignedElementsOfASignedArray()
                {
                    var source = (uint[])(object)new[] { 1, -1, 7 };
                    foreach (var x in source.Where(x => x > 6)) Log.Body(x);
                    Log.Result(source.Select(x => (long)x).Sum());
                }

                public static void StringsAsObjects()
                {
                    IEnumerable<object> source = new string[] { "a", null, "bcd" };
                    foreach (var x in source.Where(x => x is not null)) Log.Body(((string)x).Length);
                    Log.Result(source.Count(x => x is string));
                    var copy = source.ToArray();
                    Log.Result(copy.GetType() == typeof(object[]));
                    Log.Result(copy.Length);
                }

                public static void AListOfStringsAsObjects()
                {
                    IEnumerable<object> source = new List<string> { "a", "bcd" };
                    foreach (var x in source.Select(x => (string)x + "!")) Log.Body(x.Length);
                    Log.Result(source.ToArray().GetType() == typeof(object[]));
                }

                public static void AQueryOfStringsAsObjects()
                {
                    IEnumerable<object> source = new[] { "a", "bcd" }.Where(x => x.Length > 1);
                    foreach (var x in source) Log.Body(((string)x).Length);
                    Log.Result(source.Select(x => x.ToString().Length).First());
                }

                public static void TheLettersOfAString()
                {
                    foreach (var x in "a1b2".Where(x => char.IsDigit(x))) Log.Body(x);
                    Log.Result("a1b2".Count(x => x > 'a'));
                }

                public static void TheLoopOfAStructWithoutTheInterface()
                {
                    foreach (var x in new Pair(7, 8)) Log.Body(x);
                }
            }
            """;
    }
}
