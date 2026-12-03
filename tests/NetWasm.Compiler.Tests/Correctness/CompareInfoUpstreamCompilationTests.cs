// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// CompareInfo, re-ported whole from dotnet/runtime with the invariant mode NetWasm runs, behaves as desktop .NET's where
// desktop's ICU and the invariant mode agree: ordinal and ordinal-ignore-case comparison, search, prefix and suffix
// tests over strings, spans and UTF-8, the argument validation and its messages, hashing consistency, and the invariant
// CompareInfo's identity.
public sealed class CompareInfoUpstreamCompilationTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void CompareInfoBehavesAsDesktop() =>
        runner.Run(new("CompareInfoUpstream", "CompareInfoUpstream", Source, [0, 1, 7])
        {
            ExposesLegacyTrace = false,
            Matrix = new(CorpusMatrixProfile.Extended),
        });

    private const string Source = """
        using System;
        using System.Globalization;

        namespace CompareInfoUpstream;

        public static class EntryPoint
        {
            private static int Hash(string text)
            {
                var hash = 17;
                foreach (var character in text) hash = hash * 31 + character;
                return hash;
            }

            private static int Mix(int hash, int value) => hash * 31 + value;

            private static int Thrown(Func<object?> action)
            {
                try
                {
                    var value = action();
                    return value is null ? 11 : value is bool b ? (b ? 13 : 12) : value is int i ? i : Hash(value.ToString() ?? "");
                }
                catch (Exception exception)
                {
                    var kind = exception switch
                    {
                        ArgumentNullException => 2,
                        ArgumentOutOfRangeException => 3,
                        CultureNotFoundException => 5,
                        ArgumentException => 4,
                        _ => 9,
                    };
                    return kind * 1000003 + Hash(exception.Message);
                }
            }

            public static int Run(int input)
            {
                var info = CultureInfo.InvariantCulture.CompareInfo;
                var hash = Mix(17, Hash(info.Name) + (info.LCID == 0x7F ? 1 : 0));
                var words = new[] { "alpha", "ALPHA", "alphabet", "", "beta" + input, "Straße", "STRASSE", "été", "ÉTÉ", "a\u0000b" };
                foreach (var left in words)
                {
                    foreach (var right in words)
                    {
                        hash = Mix(hash, Math.Sign(info.Compare(left, right, CompareOptions.Ordinal)));
                        hash = Mix(hash, Math.Sign(info.Compare(left, right, CompareOptions.OrdinalIgnoreCase)));
                        hash = Mix(hash, info.IndexOf(left, right, CompareOptions.Ordinal) + 3 * info.IndexOf(left, right, CompareOptions.OrdinalIgnoreCase));
                        hash = Mix(hash, info.LastIndexOf(left, right, CompareOptions.Ordinal) + 3 * info.LastIndexOf(left, right, CompareOptions.OrdinalIgnoreCase));
                        hash = Mix(hash, (info.IsPrefix(left, right, CompareOptions.Ordinal) ? 1 : 0) + (info.IsSuffix(left, right, CompareOptions.OrdinalIgnoreCase) ? 2 : 0));
                        hash = Mix(hash, (info.GetHashCode(left, CompareOptions.OrdinalIgnoreCase) == info.GetHashCode(right, CompareOptions.OrdinalIgnoreCase)) ==
                            (info.Compare(left, right, CompareOptions.OrdinalIgnoreCase) == 0) ? 1 : 0);
                    }
                    hash = Mix(hash, info.IndexOf(left, 'a', CompareOptions.Ordinal) + 7 * info.IndexOf(left, 'A', CompareOptions.OrdinalIgnoreCase));
                    hash = Mix(hash, info.IsPrefix(left.AsSpan(), "al".AsSpan(), CompareOptions.OrdinalIgnoreCase) ? 1 : 0);
                    hash = Mix(hash, info.IndexOf(left.AsSpan(), "ha".AsSpan(), CompareOptions.OrdinalIgnoreCase, out var matchLength) * 10 + matchLength);
                }
                hash = Mix(hash, Thrown(() => info.Compare("a", "b", (CompareOptions)0x1000_0000)));
                hash = Mix(hash, Thrown(() => info.Compare("a", "b", CompareOptions.Ordinal | CompareOptions.IgnoreCase)));
                hash = Mix(hash, Thrown(() => info.IndexOf("abc", "b", 5, CompareOptions.Ordinal)));
                hash = Mix(hash, Thrown(() => info.IndexOf("abc", "b", 1, 9, CompareOptions.Ordinal)));
                hash = Mix(hash, Thrown(() => info.LastIndexOf("abc", "b", -2, CompareOptions.Ordinal)));
                hash = Mix(hash, Thrown(() => info.IsPrefix(null!, "a", CompareOptions.Ordinal)));
                hash = Mix(hash, Thrown(() => info.IsSuffix("a", null!, CompareOptions.Ordinal)));
                hash = Mix(hash, Thrown(() => info.Compare("abc", 1 + input % 2, 5, "abc", 0, 1, CompareOptions.Ordinal)));
                hash = Mix(hash, Thrown(() => CompareInfo.GetCompareInfo(0x7F).Name));
                hash = Mix(hash, Thrown(() => CompareInfo.GetCompareInfo(-1)));
                hash = Mix(hash, Thrown(() => CompareInfo.GetCompareInfo("", typeof(string).Assembly).Name));
                hash = Mix(hash, Thrown(() => CompareInfo.GetCompareInfo("", typeof(EntryPoint).Assembly)));
                hash = Mix(hash, Thrown(() => info.Equals(CultureInfo.InvariantCulture.CompareInfo)));
                hash = Mix(hash, Thrown(() => CompareInfo.IsSortable('a')) + Thrown(() => CompareInfo.IsSortable("abc")));
                hash = Mix(hash, Thrown(() => CompareInfo.IsSortable(null!)));
                return hash;
            }
        }
        """;
}
