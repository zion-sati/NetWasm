// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// Searches for one string or several, ordinal and ignoring ASCII and Unicode case. The cases are those of
// dotnet/runtime's StringSearchValuesTests at v11.0.1, with its reference search and its expected results: each picks
// one of the searches SearchValues has for its number of strings, their lengths and characters, and each string is
// looked for at every offset of haystacks shorter and longer than a vector. Then null and repeated strings, and random
// sets. A wrong answer throws, and the results are compared with desktop's.
public sealed class StringSearchValuesCorpusTests(CorrectnessTestRunner runner)
{
    // Four groups of the simple cases, three of the random sets, then the set, search, failure and repeated cases: each input
    // is a process of its own.
    private const int InputCount = 11;

    [Fact]
    public void StringSearchesMatchDesktopAcrossCompilerProfilesAndTargets() =>
        runner.Run(new(
            "StringSearchValuesCorpus",
            "NetWasm.Correctness.StringSearchValuesCorpus",
            Source,
            [.. Enumerable.Range(0, InputCount)])
        {
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });

    internal const string Source = """"
            using System;
            using System.Buffers;
            using System.Collections.Generic;
            using System.Linq;

            namespace NetWasm.Correctness.StringSearchValuesCorpus;

            public readonly record struct SearchCase(StringComparison Comparison, int Expected, string Text, string? Values);

            public static class EntryPoint
            {
                private static readonly (StringComparison Comparison, string[] Values)[] Sets =
                [
                    (StringComparison.Ordinal, ["a"]),
                    (StringComparison.Ordinal, ["A"]),
                    (StringComparison.Ordinal, ["a", "ab", "abc", "bc"]),
                    (StringComparison.Ordinal, ["A", "ab", "aBc", "Bc"]),
                    (StringComparison.OrdinalIgnoreCase, ["a"]),
                    (StringComparison.OrdinalIgnoreCase, ["A"]),
                    (StringComparison.OrdinalIgnoreCase, ["A", "a"]),
                    (StringComparison.OrdinalIgnoreCase, ["Ab", "Abc"]),
                    (StringComparison.OrdinalIgnoreCase, ["a", "Ab", "abc", "bC"]),
                ];

                private static readonly SearchCase[] Searches =
                [
                    new(StringComparison.Ordinal, 0, " ", "abc, "),
                    new(StringComparison.OrdinalIgnoreCase, 0, " ", "abc, "),
                    new(StringComparison.Ordinal, 0, "", ""),
                    new(StringComparison.OrdinalIgnoreCase, 0, "", "abc, "),
                    new(StringComparison.Ordinal, -1, " ", null),
                    new(StringComparison.OrdinalIgnoreCase, -1, " ", null),
                    new(StringComparison.Ordinal, -1, "", null),
                    new(StringComparison.OrdinalIgnoreCase, -1, "", null),
                    new(StringComparison.Ordinal, 1, "xbc", "abc, bc"),
                    new(StringComparison.Ordinal, 0, "foobar", "foo, bar"),
                    new(StringComparison.Ordinal, 0, "barfoo", "foo, bar"),
                    new(StringComparison.Ordinal, 0, "foofoo", "foo, bar"),
                    new(StringComparison.Ordinal, 0, "barbar", "foo, bar"),
                    new(StringComparison.Ordinal, 4, "bafofoo", "foo, bar"),
                    new(StringComparison.Ordinal, 4, "bafofoo", "bar, foo"),
                    new(StringComparison.Ordinal, 4, "fobabar", "foo, bar"),
                    new(StringComparison.Ordinal, 4, "fobabar", "bar, foo"),
                    new(StringComparison.Ordinal, 1, "abcd", "bc, cd"),
                    new(StringComparison.Ordinal, -1, " ABC", "abc"),
                    new(StringComparison.Ordinal, 1, " abc", "abc"),
                    new(StringComparison.OrdinalIgnoreCase, 1, " ABC", "abc"),
                    new(StringComparison.Ordinal, 3, "RyrIGEdt2S9", "IGEdt2, G, rIGm6i"),
                    new(StringComparison.Ordinal, 2, "Npww1HtmO", "NVOhQu, w, XeR"),
                    new(StringComparison.Ordinal, 1, "08Qq6", "8, vx, BFA4s, aLP2, hm, lmT, y, CNTB, Q, vd"),
                    new(StringComparison.Ordinal, 3, "A4sRYUhKZR1Vn8N", "F, scsx, nWBhrx, Q, 7Of, BX, huoJ, R"),
                    new(StringComparison.Ordinal, 9, "40sufu3TdzcKQfK", "3MXvo26, zPd6t, zc, c5, ypUCK3A9, K, YlX"),
                    new(StringComparison.Ordinal, 0, "111KtTGeWuV", "11, B51tJ, Z, j0DWudC, kuJRbcovn, 0T2vnT9"),
                    new(StringComparison.Ordinal, 5, "Uykbt1zWw7wylEgC", "1zWw7, Bh, 7qDgAY, w, Z, dP, V, W, Hiols, T"),
                    new(StringComparison.Ordinal, 6, "PI9yZx9AOWrUR", "4, A, MLbg, jACE, x9AZEYPbLr, 4bYTzw, W, 9AOW, O"),
                    new(StringComparison.Ordinal, 7, "KV4cRyrIGEdt2S9kbXVK", "e64, 10Yw7k, IGEdt2, G, brL, rIGm6i, Z3, FHoVN, 7P2s"),
                    new(StringComparison.OrdinalIgnoreCase, 4, "AAAA\u212ABKBkBBCCCC", "\u212A"),
                    new(StringComparison.OrdinalIgnoreCase, 6, "AAAAKB\u212ABkBBCCCC", "\u212A"),
                    new(StringComparison.OrdinalIgnoreCase, 6, "AAAAkB\u212ABKBBCCCC", "\u212A"),
                    new(StringComparison.OrdinalIgnoreCase, 4, "AAAA\u017FBSBsBBCCCC", "\u017F"),
                    new(StringComparison.OrdinalIgnoreCase, 6, "AAAASB\u017FBsBBCCCC", "\u017F"),
                    new(StringComparison.OrdinalIgnoreCase, 6, "AAAAsB\u017FBSBBCCCC", "\u017F"),
                    new(StringComparison.OrdinalIgnoreCase, 2, "\0\u1226\u2C5F\0\n\0\u1226\u1242", "hh\u0012\uFE00\u26FF\0\u6C00\u2C00\0b, \u2C5F\0"),
                    new(StringComparison.OrdinalIgnoreCase, -1, "barkbarK", "foo, bar\u212A"),
                    new(StringComparison.OrdinalIgnoreCase, 4, "bar\u212AbarK", "foo, bark"),
                    new(StringComparison.OrdinalIgnoreCase, 0, "bar\u03A3barK", "foo, bar\u03C3"),
                    new(StringComparison.OrdinalIgnoreCase, 1, "bar\u03A3barK", "foo, ar\u03C3"),
                    new(StringComparison.OrdinalIgnoreCase, 1, " foo\u0131", "foo\u0131"),
                    new(StringComparison.OrdinalIgnoreCase, 1, " foo\u0131", "bar, foo\u0131"),
                    new(StringComparison.OrdinalIgnoreCase, -1, "fooifooIfoo\u0130", "bar, foo\u0131"),
                    new(StringComparison.OrdinalIgnoreCase, -1, "fooifooIfoo\u0131", "bar, foo\u0130"),
                    // Halves of surrogate pairs.
                    new(StringComparison.Ordinal, 1, " foo\uD800bar", "foo\uD800bar, bar\uD800foo"),
                    new(StringComparison.Ordinal, -1, " foo\uD801bar", "foo\uD800bar, bar\uD800foo"),
                    new(StringComparison.Ordinal, 2, " foo\uD800bar", "oo\uD800bar, bar\uD800foo"),
                    new(StringComparison.Ordinal, -1, " foo\uD801bar", "oo\uD800bar, bar\uD800foo"),
                    new(StringComparison.OrdinalIgnoreCase, 1, " foo\uD800bar", "foo\uD800bar, bar\uD800foo"),
                    new(StringComparison.OrdinalIgnoreCase, -1, " foo\uD801bar", "foo\uD800bar, bar\uD800foo"),
                    new(StringComparison.OrdinalIgnoreCase, 2, " foo\uD800bar", "oo\uD800bar, bar\uD800foo"),
                    new(StringComparison.OrdinalIgnoreCase, -1, " foo\uD801bar", "oo\uD800bar, bar\uD800foo"),
                    new(StringComparison.OrdinalIgnoreCase, 1, " fOo\uD800bar", "Foo\uD800bar, bar\uD800foo"),
                    new(StringComparison.OrdinalIgnoreCase, -1, " fOo\uD801bar", "Foo\uD800bar, bar\uD800foo"),
                    new(StringComparison.OrdinalIgnoreCase, 2, " foo\uD800bAr", "Oo\uD800bar, bar\uD800foo"),
                    new(StringComparison.OrdinalIgnoreCase, -1, " foO\uD801bar", "oo\uD800baR, bar\uD800foo"),
                    new(StringComparison.OrdinalIgnoreCase, 1, "\uD801\uDCD8\uD8FB\uDCD8", "\uDCD8"),
                    new(StringComparison.OrdinalIgnoreCase, 1, "\uD801\uDCD8\uD8FB\uDCD8", "foo, \uDCD8"),
                    // Case conversion outside the basic plane.
                    new(StringComparison.OrdinalIgnoreCase, 1, " \U00016E40", "\U00016E60"),
                    new(StringComparison.OrdinalIgnoreCase, 1, " \U00016E40abc", "\U00016E60, abc"),
                    new(StringComparison.OrdinalIgnoreCase, 1, " abc\U00016E40", "abc\U00016E60"),
                ];

                private static readonly string[][] Simple =
                [
                    ["a"],
                    ["!"],
                    ["\u00F6"],
                    ["ab"],
                    ["a!"],
                    ["!a"],
                    ["!%"],
                    ["a\u00F6"],
                    ["\u00F6\u00F6"],
                    ["abc"],
                    ["ab!"],
                    ["a\u00F6b"],
                    ["\u00F6a\u00F6"],
                    ["abcd"],
                    ["ab!cd"],
                    ["abcde"],
                    ["abcd!"],
                    ["abcdefgh"],
                    ["abcdefghi"],
                    ["123456789"],
                    ["123456789a"],
                    ["123456789ab"],
                    ["123456789abc"],
                    ["123456789abcd"],
                    ["123456789abcde"],
                    ["123456789abcdef"],
                    ["123456789abcdefg"],
                    ["123456789abcdefgh"],
                    ["abc", "ab", "abcd"],
                    ["a", "b"],
                    ["ab", "c"],
                    ["abc", "cde"],
                    ["abc", "cd"],
                    ["ab", "de%", "ghi", "jkl!"],
                    ["abc", "def%", "ghi", "jkl!"],
                    ["ab", "d%e", "ghi", "jkl!"],
                    ["abc", "def%", "ghi", "!jkl"],
                    ["12", "45b", "789"],
                    ["123", "456", "789"],
                    ["123", "456a", "789b"],
                    ["ab", "bc"],
                    ["ab", "c!"],
                    ["ab", "c!", "!%"],
                    ["ab", "bc", "c!"],
                    ["abc", "bc"],
                    ["abc", "a012345678012345678"],
                    ["a012345678012345678", "bc012345678012345678"],
                    ["ab", "bc", "def", "ghi", "jkl", "mno", "pqr", "stu"],
                    ["abc", "def", "ghi", "jkl", "mno", "pqr", "stu", "vwx"],
                    ["ab", "bc", "def", "ghi", "jkl", "mno", "pqr", "stu", "vwx"],
                    ["abc", "def", "ghi", "jkl", "mno", "pqr", "stu", "vwx", "yab"],
                ];

                private static int hash;

                public static int Run(int input)
                {
                    hash = 17;
                    switch (input)
                    {
                        case < 4:
                            for (var index = input; index < Simple.Length; index += 4)
                                SimpleValues(Simple[index]);
                            break;
                        case < 7:
                            RandomSets(input - 4);
                            RandomSets(input - 1);
                            break;
                        case 7:
                            foreach (var (comparison, values) in Sets)
                                Contains(comparison, values);
                            break;
                        case 8:
                            foreach (var search in Searches)
                                IndexOfAny(search.Comparison, search.Expected, search.Text, search.Values, true);
                            break;
                        case 9:
                            Failures();
                            break;
                        default:
                            Repeated();
                            break;
                    }
                    return hash;
                }

                private static void Same(int expected, int actual, string what)
                {
                    if (expected != actual)
                        throw new InvalidOperationException($"{what}: expected {expected}, got {actual}");
                    hash = unchecked(hash * 31 + actual);
                }

                private static void Same(bool expected, bool actual, string what) => Same(expected ? 1 : 0, actual ? 1 : 0, what);

                private static void Contains(StringComparison comparison, string[] values)
                {
                    const string Other = "Hello world";
                    var set = SearchValues.Create(values, comparison);
                    Same(false, set.Contains(Other), Other);
                    All([], -1, -1, -1, -1);
                    All([Other], -1, 0, -1, 0);
                    All([Other, Other], -1, 0, -1, 1);
                    foreach (var value in values)
                    {
                        Same(true, set.Contains(value), value);
                        var cased = value.ToLowerInvariant();
                        if (value == cased)
                            cased = value.ToUpperInvariant();
                        if (value != cased)
                            Same(comparison == StringComparison.OrdinalIgnoreCase, set.Contains(cased), cased);
                        Places(value);
                        if (comparison == StringComparison.OrdinalIgnoreCase)
                            Places(cased);
                        else if (value != cased)
                        {
                            // Another string of the set may be this one in the other case.
                            var found = values.Contains(cased) ? 0 : -1;
                            All([cased], found, -1 - found, found, -1 - found);
                        }
                    }

                    void Places(string value)
                    {
                        All([value], 0, -1, 0, -1);
                        All([value, value], 0, -1, 1, -1);
                        All([value, Other], 0, 1, 0, 1);
                        All([value, Other, Other], 0, 1, 0, 2);
                        All([Other, value], 1, 0, 1, 0);
                        All([Other, Other, value], 2, 0, 2, 1);
                        All([Other, value, Other], 1, 0, 1, 2);
                        All([value, Other, value], 0, 1, 2, 1);
                    }

                    void All(string[] strings, int any, int anyExcept, int last, int lastExcept)
                    {
                        ReadOnlySpan<string> span = strings;
                        Same(any, span.IndexOfAny(set), "any");
                        Same(anyExcept, span.IndexOfAnyExcept(set), "any except");
                        Same(last, span.LastIndexOfAny(set), "last");
                        Same(lastExcept, span.LastIndexOfAnyExcept(set), "last except");
                        Same(any >= 0, span.ContainsAny(set), "contains any");
                        Same(anyExcept >= 0, span.ContainsAnyExcept(set), "contains any except");
                    }
                }

                private static int Reference(ReadOnlySpan<char> text, string[] values, StringComparison comparison)
                {
                    var first = int.MaxValue;
                    foreach (var value in values)
                    {
                        var index = text.IndexOf(value, comparison);
                        if ((uint)index < (uint)first)
                            first = index;
                    }

                    return first == int.MaxValue ? -1 : first;
                }

                // Every length up to more than a vector of chars and a needle, then those beside two, three and six vectors.
                private static readonly int[] EveryLength =
                    [0, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11, 12, 13, 14, 15, 16, 17, 18, 19, 20, 23, 24, 25, 31, 32, 33, 49];

                private static readonly int[] FewLengths = [9, 19];

                private static void IndexOfAny(StringComparison comparison, int expected, string text, string? list, bool every)
                {
                    string[] values = list is null ? [] : list.Split(", ");
                    var set = SearchValues.Create(values, comparison);
                    Same(expected, Reference(text, values, comparison), "reference");
                    Same(expected, text.AsSpan().IndexOfAny(set), text);
                    Same(expected >= 0, text.AsSpan().ContainsAny(set), text);
                    if (list is null || set.Contains(string.Empty))
                        return;
                    var cased = values;
                    if (comparison == StringComparison.OrdinalIgnoreCase)
                        cased = values.SelectMany(value => new[] { value, value.ToUpperInvariant(), value.ToLowerInvariant() }).Distinct()
                            .Where(value => values.Any(original => value.Equals(original, comparison))).ToArray();
                    var used = comparison == StringComparison.Ordinal ? list : list.ToUpperInvariant() + list.ToLowerInvariant();
                    char[] markers = ['\0', '\u00FC', First('0', 10), First('a', 26), First('A', 26)];
                    var shortest = values.MinBy(value => value.Length)!;
                    // A search can change with the haystack's length, from vectors to Rabin-Karp for one.
                    foreach (var length in every ? EveryLength : FewLengths)
                        foreach (var marker in every ? markers : markers.AsSpan(1, 2))
                            if (!list.Contains(marker))
                                At(new char[length], marker);

                    char First(char start, int count)
                    {
                        for (var index = 0; index < count; index++)
                            if (!used.Contains((char)(start + index)))
                                return (char)(start + index);
                        return '\u00FC';
                    }

                    void At(char[] haystack, char marker)
                    {
                        haystack.AsSpan().Fill(marker);
                        Same(-1, haystack.AsSpan().IndexOfAny(set), "none");
                        foreach (var value in cased)
                            for (var offset = 0; offset <= haystack.Length - value.Length; offset++)
                            {
                                haystack.AsSpan().Fill(marker);
                                shortest.CopyTo(haystack.AsSpan(haystack.Length - shortest.Length));
                                value.CopyTo(haystack.AsSpan(offset));
                                Same(offset, haystack.AsSpan().IndexOfAny(set), value);
                            }

                        if (text == values[0])
                            return;
                        for (var offset = 0; offset <= haystack.Length - text.Length; offset++)
                        {
                            haystack.AsSpan().Fill(marker);
                            text.CopyTo(haystack.AsSpan(haystack.Length - text.Length));
                            text.CopyTo(haystack.AsSpan(offset));
                            Same(expected < 0 ? -1 : offset + expected, haystack.AsSpan().IndexOfAny(set), text);
                        }
                    }
                }

                private static void SimpleValues(string[] values)
                {
                    Core(values, true);
                    if (values.Any(value => value.Contains('a')))
                    {
                        Core(values.Select(value => value.Replace('a', 'A')).ToArray(), false);
                        Core(values.Select(value => value.Replace('a', '7')).ToArray(), false);
                    }

                    var place = values.Length / 2;
                    var original = values[place];
                    foreach (var changed in new[]
                    {
                        $"{original}\u00F6", $"\u00F6{original}", $"{original[0]}\u00F6{original.AsSpan(1)}",
                        $"{original}\u2049", $"\u2049{original}", $"{original[0]}\u2049{original.AsSpan(1)}",
                        $"{original[0]}\0{original.AsSpan(1)}", $"\0{original}", $"{original}\0",
                    })
                    {
                        var copy = (string[])values.Clone();
                        copy[place] = changed;
                        Core(copy, false);
                    }
                }

                private static void Core(string[] values, bool every)
                {
                    var text = values[0];
                    foreach (var comparison in new[] { StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase })
                    {
                        Contains(comparison, values);
                        IndexOfAny(comparison, 0, text, string.Join(", ", values), every);
                        var set = SearchValues.Create(values, comparison);
                        for (var index = 0; index < text.Length - 1; index++)
                            foreach (var replacement in "AaBb _!\u00F6")
                            {
                                var changed = $"{text.AsSpan(0, index)}{replacement}{text.AsSpan(index + 1)}";
                                Same(Reference(changed, values, comparison), changed.AsSpan().IndexOfAny(set), changed);
                            }
                    }
                }

                private static void Failures()
                {
                    foreach (var comparison in Enum.GetValues<StringComparison>())
                        Same(comparison is not (StringComparison.Ordinal or StringComparison.OrdinalIgnoreCase),
                            Throws<ArgumentException>(["abc"], comparison) is not null, "comparison");
                    foreach (var comparison in new[] { StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase })
                        foreach (var values in new string?[][] { [null], ["foo", null, "bar"], [null, "foo"], ["foo", "foo", null], [null, null], ["", null] })
                        {
                            var failure = Throws<ArgumentNullException>(values, comparison);
                            Same(true, failure?.ParamName == "values", "null value");
                            foreach (var letter in failure!.Message)
                                hash = unchecked(hash * 31 + letter);
                        }
                }

                private static T? Throws<T>(string?[] values, StringComparison comparison) where T : Exception
                {
                    try
                    {
                        SearchValues.Create(values!, comparison);
                        return null;
                    }
                    catch (T failure)
                    {
                        return failure;
                    }
                }

                private static void Repeated()
                {
                    string[][] sets =
                    [
                        ["foo", "foo"], ["foo", "FOO"], ["foo", "Foo", "fOO", "foo"], ["", ""], ["", "foo", ""], ["ab", "abc", "ab", "abc"],
                        ["foo", "bar", "foo", "bar"], ["\u03C3x", "\u03A3x", "\u03C2x"], ["\u212A", "k", "K"], ["a", "a", "a"],
                    ];
                    foreach (var values in sets)
                        foreach (var comparison in new[] { StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase })
                        {
                            var set = SearchValues.Create(values, comparison);
                            foreach (var text in new[] { "", "x", "a foo b", "A FOO B", "zzzzzzzzzzzzzzzzzzzzzzzzzzzzbar", "ABC", "xx\u03A3X", "\u212A", "k" })
                            {
                                Same(Reference(text, values, comparison), text.AsSpan().IndexOfAny(set), text);
                                Same(values.Any(value => value.Equals(text, comparison)), set.Contains(text), text);
                            }
                        }
                }

                // dotnet/runtime's random test with its seed, on fewer characters.
                private static void RandomSets(int part)
                {
                    var random = new Random(42 + part);
                    var ascii = new char[4096];
                    var simple = new char[4096];
                    var any = new char[4096];
                    for (var index = 0; index < ascii.Length; index++)
                    {
                        ascii[index] = (char)random.Next(0, 128);
                        var next = random.Next(26 * 2 + 10);
                        simple[index] = (char)(next + (next < 10 ? '0' : next < 36 ? 'a' - 10 : 'A' - 36));
                        any[index] = (char)random.Next(0, 65536);
                    }

                    int[] counts = [1, 2, 8, 20, 100];
                    foreach (var source in new[] { ascii, simple, any })
                        foreach (var count in counts)
                            foreach (var longest in new[] { 2, 8, 40 })
                                foreach (var comparison in new[] { StringComparison.Ordinal, StringComparison.OrdinalIgnoreCase })
                                {
                                    var values = new string[count];
                                    for (var index = 0; index < count; index++)
                                        values[index] = Slice(source, random, 1 + random.Next(longest)).ToString();
                                    var set = SearchValues.Create(values, comparison);
                                    for (var round = 0; round < 6; round++)
                                    {
                                        var text = Slice(source, random, random.Next(round < 3 ? 60 : 400));
                                        Same(Reference(text, values, comparison), text.IndexOfAny(set), "random");
                                    }
                                }
                }

                private static ReadOnlySpan<char> Slice(char[] source, Random random, int length) =>
                    source.AsSpan(random.Next(source.Length - length), length);

                public static int Trace() => 0;
            }
            """";
}
