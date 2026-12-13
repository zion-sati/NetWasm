// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Spans over freshly allocated strings and arrays compared with short literals (OrdinalLiteralSpanComparisonRewriter),
// with allocations between the span's making and its comparison so a moving collector relocates what the span points
// into: SequenceEqual, a constant pattern, StartsWith and EndsWith with and without StringComparison.Ordinal, Equals,
// the literal on the left, a slice, a stack span and a span switch, at every level, as desktop .NET runs them.
public sealed class OrdinalLiteralSpanCorpusTests(CorrectnessTestRunner runner)
{
    public static TheoryData<FinalWasmOptimization> Levels =>
    [
        FinalWasmOptimization.O0, FinalWasmOptimization.O1, FinalWasmOptimization.Oz, FinalWasmOptimization.O3,
    ];

    [Theory]
    [MemberData(nameof(Levels))]
    public void SpanLiteralComparesRunAsDesktopDoes(FinalWasmOptimization optimization) =>
        runner.Run(new("OrdinalLiteralSpan" + optimization, "OrdinalLiteralSpan", Source, [.. Enumerable.Range(0, 12)])
        {
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
        });

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        namespace OrdinalLiteralSpan;

        public static class EntryPoint
        {
            private static readonly string[] Words =
            [
                "", "a", "ab", "abc", "abcd", "abcde", "abcdefgh", "abcdefghi", "abcdefghijklmnop", "abcdefghijklmnopq",
                "alpha", "beta", "gamma", "delta", "epsilon", "zeta", "eta", "content-type", "Content-Length", "é€x", "😀",
            ];

            public static int RunDesktop(int input) => Run(input);
            public static int Trace() => 0;

            private static object? s_keep;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Churn(int count)
            {
                for (var i = 0; i < count; i++) s_keep = new int[i % 7 + 1];
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Score(ReadOnlySpan<char> v)
            {
                var score = 0;
                if (v.SequenceEqual("a")) score |= 1;
                if (v is "abcde") score |= 2;
                if ("abcdefghijklmnop".AsSpan().SequenceEqual(v)) score |= 4;
                if (v.StartsWith("ab")) score |= 8;
                if (v.EndsWith("hi")) score |= 16;
                if (v.Equals("content-type", StringComparison.Ordinal)) score |= 32;
                if (v.StartsWith("Content-", StringComparison.Ordinal)) score |= 64;
                if (v.EndsWith("€x", StringComparison.Ordinal)) score |= 128;
                if (v.SequenceEqual("abcdefghijklmnopq")) score |= 256;
                if (v.StartsWith("")) score |= 512;
                score += v switch
                {
                    "alpha" => 1024, "beta" => 2048, "gamma" => 3072, "delta" => 4096, "epsilon" => 5120, "zeta" => 6144,
                    "eta" => 7168, _ => 0,
                };
                return score;
            }

            public static int Run(int input)
            {
                var total = 0;
                for (var round = 0; round <= input; round++)
                {
                    foreach (var word in Words)
                    {
                        // A copy made now, so a collection between here and the comparison may move it.
                        var copy = new string(word.AsSpan());
                        var span = copy.AsSpan();
                        Churn(round + 3);
                        total = total * 31 + Score(span);
                        var chars = copy.ToCharArray();
                        Churn(2);
                        total = total * 31 + Score(chars);
                        if (copy.Length > 1)
                        {
                            total = total * 31 + Score(copy.AsSpan(1));
                        }
                        Span<char> stack = stackalloc char[copy.Length];
                        copy.AsSpan().CopyTo(stack);
                        total = total * 31 + Score(stack);
                    }
                }
                return total;
            }
        }
        """;
}
