// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

public sealed class StringInternCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void InternedStringsMatchDesktopAcrossTargets() =>
        runner.Run(new(
            "StringInternCorpus",
            "NetWasm.Correctness.StringIntern",
            """
            using System;

            namespace NetWasm.Correctness.StringIntern;

            public static class EntryPoint
            {
                public static int Run(int input) => input switch
                {
                    0 => FirstCopyIsKept(),
                    1 => OnlyInternedStringsAreFound(),
                    2 => ManyStrings(),
                    3 => LiteralsAreInterned(),
                    4 => LiteralsAreFoundFirst(),
                    5 => LiteralsOfEveryLength(),
                    _ => Nulls(),
                };

                // Built at run time: a literal is interned from the start on desktop.
                private static string Make(int value) => "intern " + value.ToString();

                private static int FirstCopyIsKept()
                {
                    var first = Make(1);
                    var second = Make(1);
                    return (ReferenceEquals(string.Intern(first), first) ? 1 : 0)
                        + (ReferenceEquals(string.Intern(second), first) ? 10 : 0)
                        + (ReferenceEquals(string.IsInterned(second), first) ? 100 : 0)
                        + (ReferenceEquals(string.Intern(first), first) ? 1000 : 0);
                }

                private static int OnlyInternedStringsAreFound()
                {
                    var before = string.IsInterned(Make(2)) is null;
                    string.Intern(Make(2));
                    return (before ? 1 : 0) + (string.IsInterned(Make(2)) is null ? 0 : 10) + (string.IsInterned(Make(3)) is null ? 100 : 0);
                }

                // Enough for the table to grow, few enough for GC stress, which collects before every allocation.
                private static int ManyStrings()
                {
                    var kept = new string[2_000];
                    for (var index = 0; index < kept.Length; index++) kept[index] = string.Intern(Make(1_000 + index));
                    var same = 0;
                    for (var index = 0; index < kept.Length; index++) if (ReferenceEquals(string.Intern(Make(1_000 + index)), kept[index])) same++;
                    return same;
                }

                private static string Copy(string text) => new(text.ToCharArray());

                // An equal string made at run time gives the program's literal back.
                private static int LiteralsAreInterned()
                {
                    var literal = "a literal of the program";
                    var copy = Copy(literal);
                    return (ReferenceEquals(copy, literal) ? 0 : 1)
                        + (ReferenceEquals(string.Intern(copy), literal) ? 10 : 0)
                        + (ReferenceEquals(string.Intern(literal), literal) ? 100 : 0)
                        + (ReferenceEquals(string.Intern(Copy(literal)), literal) ? 1000 : 0);
                }

                // IsInterned before any Intern: the table holds the literals from its first use.
                private static int LiteralsAreFoundFirst()
                {
                    var literal = "another literal of the program";
                    return (ReferenceEquals(string.IsInterned(Copy(literal)), literal) ? 1 : 0)
                        + (ReferenceEquals(string.IsInterned(literal), literal) ? 10 : 0)
                        + (string.IsInterned(Make(4)) is null ? 100 : 0)
                        + (ReferenceEquals(string.IsInterned(Copy("")), "") ? 1000 : 0);
                }

                // Each length ends its object at another place, and a NUL or a surrogate is a character like any other.
                private static int LiteralsOfEveryLength()
                {
                    string[] literals = ["", "q", "qw", "qwe", "qwer", "qwert", "qwerty", "qwertyu", "qwertyui", "q\0w", "\uD83D\uDE00", "\uD83D", "\0"];
                    var found = 0;
                    foreach (var literal in literals)
                    {
                        if (ReferenceEquals(string.IsInterned(Copy(literal)), literal)) found++;
                        if (ReferenceEquals(string.Intern(Copy(literal)), literal)) found += 100;
                    }
                    return found;
                }

                private static int Nulls()
                {
                    var score = 0;
                    try { string.Intern(null!); } catch (ArgumentNullException exception) { score += exception.ParamName == "str" ? 1 : 0; }
                    try { string.IsInterned(null!); } catch (ArgumentNullException exception) { score += exception.ParamName == "str" ? 10 : 0; }
                    return score;
                }

                public static int Trace() => 0;
            }
            """,
            [0, 1, 2, 3, 4, 5, 6])
        {
            ExecuteWasm64 = true,
            ExecuteOptimizedWasm = true,
        });
}
