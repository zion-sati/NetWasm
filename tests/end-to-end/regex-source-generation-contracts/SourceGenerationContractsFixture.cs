// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text;
using System.Text.RegularExpressions;

namespace NetWasm.Tests.RegexSourceGeneration.ContractsFixture;

// One pattern for each construct the regex generator writes code for. A case's value is a hash of everything the
// generated regex reports about its inputs, or -1 where the interpreter reports something else for the same pattern.
internal static partial class Patterns
{
    [GeneratedRegex("""needle""", RegexOptions.None)]
    internal static partial Regex Literal { get; }

    [GeneratedRegex("""needle""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    internal static partial Regex LiteralIgnoreCase { get; }

    [GeneratedRegex("""k+""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    internal static partial Regex KelvinIgnoreCase { get; }

    [GeneratedRegex("""cat|category|dog""", RegexOptions.None)]
    internal static partial Regex Alternation { get; }

    [GeneratedRegex("""alpha|bravo|charlie|delta|echo|foxtrot|golf""", RegexOptions.None)]
    internal static partial Regex ManyLiterals { get; }

    [GeneratedRegex("""alpha|bravo|charlie|delta|echo""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    internal static partial Regex ManyLiteralsIgnoreCase { get; }

    [GeneratedRegex("""^[^@\s]+@[^@\s]+\.[a-z]{2,}$""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    internal static partial Regex Email { get; }

    [GeneratedRegex("""(?<year>\d{4})-(?<month>\d{2})-(?<day>\d{2})""", RegexOptions.None)]
    internal static partial Regex Date { get; }

    [GeneratedRegex("""\b(?:(?:25[0-5]|2[0-4]\d|1?\d?\d)(?:\.(?!$)|\b)){4}\b""", RegexOptions.None)]
    internal static partial Regex Address { get; }

    [GeneratedRegex("""\b[0-9a-f]{8}(?:-[0-9a-f]{4}){3}-[0-9a-f]{12}\b""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    internal static partial Regex Identifier { get; }

    [GeneratedRegex("""(?<scheme>https?)://(?<host>[^/:\s]+)(?::(?<port>\d+))?(?<path>/[^\s?#]*)?""", RegexOptions.None)]
    internal static partial Regex Uri { get; }

    [GeneratedRegex("""<(?<name>\w+)[^>]*>(?<body>.*?)</\k<name>>""", RegexOptions.Singleline)]
    internal static partial Regex Tag { get; }

    [GeneratedRegex("""a.*?b""", RegexOptions.None)]
    internal static partial Regex Lazy { get; }

    [GeneratedRegex("""\w{2,4}?\d""", RegexOptions.None)]
    internal static partial Regex LazyBounded { get; }

    [GeneratedRegex("""(\w+)(\d)(\w*)""", RegexOptions.None)]
    internal static partial Regex GreedyBacktracks { get; }

    [GeneratedRegex("""(?:(a+)(b*))+c""", RegexOptions.None)]
    internal static partial Regex NestedLoops { get; }

    [GeneratedRegex("""(?>a+)b|(?>a+)""", RegexOptions.None)]
    internal static partial Regex Atomic { get; }

    [GeneratedRegex("""\w+(?=:)""", RegexOptions.None)]
    internal static partial Regex Lookahead { get; }

    [GeneratedRegex("""foo(?!bar)\w*""", RegexOptions.None)]
    internal static partial Regex NegativeLookahead { get; }

    [GeneratedRegex("""(?<=\$)\d+(?:\.\d\d)?""", RegexOptions.None)]
    internal static partial Regex Lookbehind { get; }

    [GeneratedRegex("""(?<!un)happy""", RegexOptions.None)]
    internal static partial Regex NegativeLookbehind { get; }

    [GeneratedRegex("""\b(\w+)\s+\1\b""", RegexOptions.None)]
    internal static partial Regex Backreference { get; }

    [GeneratedRegex("""^(\()?\d+(?(1)\))$""", RegexOptions.None)]
    internal static partial Regex Conditional { get; }

    [GeneratedRegex("""^(?:[^()]|(?<open>\()|(?<-open>\)))*(?(open)(?!))$""", RegexOptions.None)]
    internal static partial Regex Balancing { get; }

    [GeneratedRegex("""(\w)(?<digit>\d)""", RegexOptions.ExplicitCapture)]
    internal static partial Regex ExplicitCapture { get; }

    [GeneratedRegex("""(\d+)  \s*  [+*] \s* (\d+) # sum or product""", RegexOptions.IgnorePatternWhitespace)]
    internal static partial Regex PatternWhitespace { get; }

    [GeneratedRegex("""^(\w+)$""", RegexOptions.Multiline)]
    internal static partial Regex Lines { get; }

    [GeneratedRegex("""\w+\Z""", RegexOptions.None)]
    internal static partial Regex LastLine { get; }

    [GeneratedRegex("""\w+\z""", RegexOptions.None)]
    internal static partial Regex End { get; }

    [GeneratedRegex("""\G\d\d""", RegexOptions.None)]
    internal static partial Regex Contiguous { get; }

    [GeneratedRegex("""\Bing\b""", RegexOptions.None)]
    internal static partial Regex NonBoundary { get; }

    [GeneratedRegex("""x*""", RegexOptions.None)]
    internal static partial Regex EmptyMatches { get; }

    [GeneratedRegex("""\d+\w""", RegexOptions.RightToLeft)]
    internal static partial Regex RightToLeft { get; }

    [GeneratedRegex("""\d+\w*""", RegexOptions.ECMAScript)]
    internal static partial Regex Script { get; }

    [GeneratedRegex("""\p{Lu}\p{Ll}+|\p{Nd}+""", RegexOptions.None)]
    internal static partial Regex Categories { get; }

    [GeneratedRegex("""[a-z-[aeiou]]+""", RegexOptions.None)]
    internal static partial Regex Subtraction { get; }

    [GeneratedRegex("""[^,;\r\n]+""", RegexOptions.None)]
    internal static partial Regex NotSet { get; }

    [GeneratedRegex("""[\uD83C][\uDCA1-\uDCAE]""", RegexOptions.None)]
    internal static partial Regex Surrogates { get; }

    [GeneratedRegex("""([\x1f\xa1-\xae]{5})|([\x1f\xb1-\xbe]{5})""", RegexOptions.ECMAScript)]
    internal static partial Regex Flush { get; }

    [GeneratedRegex("""(?:[\xa1\xb1\xd1]{2,4})|(?:[\xae\xbe\xde]{2,4})|(?:[\xad\xbd\xdd]{2,4})""", RegexOptions.ECMAScript)]
    internal static partial Regex OfAKind { get; }

    [GeneratedRegex("""a(?i)b(?-i)c""", RegexOptions.None)]
    internal static partial Regex InlineOptions { get; }

    [GeneratedRegex("""[-+]?(?:\d+\.?\d*|\.\d+)(?:[eE][-+]?\d+)?""", RegexOptions.None)]
    internal static partial Regex Number { get; }

    [GeneratedRegex("^(\\w+\\s?)*$", RegexOptions.None, matchTimeoutMilliseconds: 50)]
    internal static partial Regex Slow { get; }
}

public static class EntryPoint
{
    public static int Run(int input) => input switch
    {
        0 => Compare(Patterns.Literal, "hay needle hay needle", "needl", "needleneedle"),
        1 => Compare(Patterns.LiteralIgnoreCase, "Hay NEEDLE nEeDlE", "need"),
        2 => Compare(Patterns.KelvinIgnoreCase, "kK\u212A x", "none"),
        3 => Compare(Patterns.Alternation, "category dog cat", "cow"),
        4 => Compare(Patterns.ManyLiterals, "xx golf yy bravo zz alpha", "hotel india"),
        5 => Compare(Patterns.ManyLiteralsIgnoreCase, "xx Echo yy BRAVO", "Zulu"),
        6 => Compare(Patterns.Email, "ann.lee@Example.COM", "ann@x", "a b@c.de"),
        7 => Compare(Patterns.Date, "on 2026-12-23 and 1999-01-02", "20-1-1"),
        8 => Compare(Patterns.Address, "at 192.168.1.254 and 10.0.0.1 now", "256.1.1"),
        9 => Compare(Patterns.Identifier, "id 0F8FAD5B-D9CB-469f-a165-70867728950e.", "0f8fad5b-d9cb"),
        10 => Compare(Patterns.Uri, "see https://a.example:8443/x/y?q and http://b.example", "ftp://c"),
        11 => Compare(Patterns.Tag, "<b>x</b><i>y\nz</i>", "<b>x</i>"),
        12 => Compare(Patterns.Lazy, "aXXbYYb aab", "aaa"),
        13 => Compare(Patterns.LazyBounded, "abcd1 ab2 a3", "__"),
        14 => Compare(Patterns.GreedyBacktracks, "ab12cd3", "!!"),
        15 => Compare(Patterns.NestedLoops, "aabaabbc abab", "aab"),
        16 => Compare(Patterns.Atomic, "aaab aaa", "b"),
        17 => Compare(Patterns.Lookahead, "key: value other:x", "none"),
        18 => Compare(Patterns.NegativeLookahead, "foobar foobaz foo", "bar"),
        19 => Compare(Patterns.Lookbehind, "cost $12.50 or $7 not 9", "12"),
        20 => Compare(Patterns.NegativeLookbehind, "unhappy happy", "sad"),
        21 => Compare(Patterns.Backreference, "The the the cat sat sat", "no pair"),
        22 => Compare(Patterns.Conditional, "(12)", "12", "(12"),
        23 => Compare(Patterns.Balancing, "(a(b)c)", "((a)", "a)"),
        24 => Compare(Patterns.ExplicitCapture, "a1b2", "ab"),
        25 => Compare(Patterns.PatternWhitespace, "1 + 2, 3*4", "1-2"),
        26 => Compare(Patterns.Lines, "one\ntwo words\nthree", "\n\n"),
        27 => Compare(Patterns.LastLine, "a b\n", "a b\n\n"),
        28 => Compare(Patterns.End, "a b", "a b\n"),
        29 => Compare(Patterns.Contiguous, "1234x56", "x12"),
        30 => Compare(Patterns.NonBoundary, "going ing sing", "in"),
        31 => Compare(Patterns.EmptyMatches, "axxb", ""),
        32 => Compare(Patterns.RightToLeft, "a12b345c", "none"),
        33 => Compare(Patterns.Script, "\u0661 12a\u00e9", "x"),
        34 => Compare(Patterns.Categories, "\u00c9ric \u03a9\u03bc \u0663\u0664 x", "--"),
        35 => Compare(Patterns.Subtraction, "rhythm and blues", "aeiou"),
        36 => Compare(Patterns.NotSet, "a,b;;c\r\nd", ",;"),
        37 => Compare(Patterns.Surrogates, "x\U0001F0A1\U0001F0AE\U0001F0B1", "x"),
        38 => Compare(Patterns.Flush, "\u001f\u00a1\u001f\u00a2\u001f\u00a3", "\u001f"),
        39 => Compare(Patterns.OfAKind, "\u00a1\u00b1\u00d1x\u00ad\u00bd", "\u00a1"),
        40 => Compare(Patterns.InlineOptions, "aBc abC", "ABC"),
        41 => Compare(Patterns.Number, "-1.5e10, .25 +7.", "e"),
        42 => TimesOut(),
        _ => throw new ArgumentOutOfRangeException(nameof(input)),
    };

    private static int Compare(Regex generated, params string[] texts)
    {
        var interpreted = new Regex(generated.ToString(), generated.Options & ~RegexOptions.Compiled);
        var report = new StringBuilder();
        foreach (var text in texts)
        {
            var actual = Report(generated, text);
            if (actual != Report(interpreted, text)) return -1;
            report.Append(actual);
        }

        return Hash(report.ToString());
    }

    private static string Report(Regex regex, string text)
    {
        var report = new StringBuilder();
        for (var match = regex.Match(text); match.Success; match = match.NextMatch())
        {
            foreach (Group group in match.Groups)
            {
                report.Append('[').Append(group.Name).Append(group.Success ? '+' : '-').Append(group.Index).Append(':').Append(group.Length);
                foreach (Capture capture in group.Captures) report.Append('(').Append(capture.Index).Append(' ').Append(capture.Value).Append(')');
                report.Append(']');
            }
        }

        foreach (var match in regex.EnumerateMatches(text)) report.Append(match.Index).Append('/').Append(match.Length).Append(' ');
        return report.Append(regex.IsMatch(text)).Append(regex.Count(text))
            .Append(regex.Replace(text, "<$0>")).Append('|').Append(regex.Replace(text, static match => match.Value + match.Index))
            .Append('|').AppendJoin(',', regex.Split(text)).ToString();
    }

    private static int TimesOut()
    {
        try
        {
            return Patterns.Slow.IsMatch(new string('a', 60) + "!") ? -2 : -3;
        }
        catch (RegexMatchTimeoutException failure)
        {
            return (int)failure.MatchTimeout.TotalMilliseconds;
        }
    }

    private static int Hash(string text)
    {
        var hash = 17;
        foreach (var c in text) hash = unchecked(hash * 31 + c);
        return hash & 0x7fffffff;
    }
}
