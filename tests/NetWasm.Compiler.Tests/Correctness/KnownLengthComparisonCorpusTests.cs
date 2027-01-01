// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Linq;
using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// Comparisons of a length the code fixes (KnownLengthSequenceEqualRewriter): each length up to past the longest compared in place,
// equal and with any one byte changed, before, in and after the block, against an array and against UTF-8 text in the module; and
// the comparisons of characters that go the same way.
public sealed class KnownLengthComparisonCorpusTests(CorrectnessTestRunner runner)
{
    private const int Longest = 34;

    public static TheoryData<FinalWasmOptimization> Levels =>
    [
        FinalWasmOptimization.O0, FinalWasmOptimization.O1, FinalWasmOptimization.Oz, FinalWasmOptimization.O3,
    ];

    [Theory]
    [MemberData(nameof(Levels))]
    public void KnownLengthComparisonsRunAsDesktopDoes(FinalWasmOptimization optimization) =>
        runner.Run(new("KnownLengthComparison" + optimization, "KnownLengthComparison", Source, [.. Enumerable.Range(0, 4)])
        {
            ReportAllMismatches = true,
            Optimization = optimization,
            ExecuteOptimizedWasm = optimization is not (FinalWasmOptimization.None or FinalWasmOptimization.O0),
        });

    private static string Text(int length) => new([.. Enumerable.Range(0, length).Select(static at => (char)('A' + at))]);

    private static string Cases(string format) => string.Concat(Enumerable.Range(0, Longest + 1).Select(length =>
        format.Replace("$N", length.ToString(System.Globalization.CultureInfo.InvariantCulture)).Replace("$T", Text(length).Replace("\\", "\\\\", StringComparison.Ordinal))));

    private static string Source => """
        using System;
        using System.Runtime.CompilerServices;
        namespace KnownLengthComparison;

        public static class EntryPoint
        {
            public static int RunDesktop(int input) => Run(input);
            public static int Trace() => s_compared;

            private static int s_compared;

            public static int Run(int input) => input switch { 0 => Arrays(), 1 => Texts(), 2 => Characters(), _ => Branches() };

            private static byte[] Bytes()
            {
                var bytes = new byte[40];
                for (var i = 0; i < bytes.Length; i++) bytes[i] = (byte)('A' + i - 2);
                return bytes;
            }

            private static int Add(int hash, bool equal)
            {
                s_compared++;
                return unchecked(hash * 31 + (equal ? 7 : 3));
            }

            private static int Arrays()
            {
                var (one, two) = (Bytes(), Bytes());
                var hash = 17;
                for (var changed = -1; changed < one.Length; changed++)
                {
                    if (changed >= 0) one[changed] ^= 0x80;
                    hash = AllArrays(hash, one, two);
                    if (changed >= 0) one[changed] ^= 0x80;
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AllArrays(int hash, byte[] one, byte[] two)
            {
        """ + Cases("        hash = Add(hash, one.AsSpan(2, $N).SequenceEqual(two.AsSpan(2, $N)));\n") + """
                return hash;
            }

            private static int Texts()
            {
                var one = Bytes();
                var hash = 17;
                for (var changed = -1; changed < one.Length; changed++)
                {
                    if (changed >= 0) one[changed] ^= 1;
                    hash = AllTexts(hash, one.AsSpan(2));
                    if (changed >= 0) one[changed] ^= 1;
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AllTexts(int hash, ReadOnlySpan<byte> one)
            {
        """ + Cases("        hash = Add(hash, one.StartsWith(\"$T\"u8));\n") + """
                return hash;
            }

            private static int Characters()
            {
                var hash = 17;
                var text = "ABCDEFGHIJKLMNOPQRSTUVWXYZ".ToCharArray();
                for (var changed = -1; changed < 18; changed++)
                {
                    if (changed >= 0) text[changed] ^= (char)0x100;
                    hash = AllCharacters(hash, text);
                    if (changed >= 0) text[changed] ^= (char)0x100;
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int AllCharacters(int hash, ReadOnlySpan<char> text)
            {
                hash = Add(hash, text.StartsWith("A"));
                hash = Add(hash, text.StartsWith("AB"));
                hash = Add(hash, text.StartsWith("ABC"));
                hash = Add(hash, text[..4] is "ABCD");
                hash = Add(hash, text[..5].SequenceEqual("ABCDE"));
                hash = Add(hash, text.StartsWith("ABCDEFGHIJKLMNOP"));
                return Add(hash, text.StartsWith("ABCDEFGHIJKLMNOPQ"));
            }

            // The answer decides a branch, waits on the stack with other values, and is negated.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Kind(ReadOnlySpan<byte> name, int total) =>
                total + (name.Length == 3 && name.SequenceEqual("sku"u8) ? 1
                    : name.Length == 8 && name.SequenceEqual("quantity"u8) ? 2
                    : name.Length == 9 && !name.SequenceEqual("unitPrice"u8) ? 3 : 4) * (name.StartsWith("s"u8) ? 10 : 100);

            private static int Branches()
            {
                var hash = Kind("sku"u8, 5);
                hash = unchecked(hash * 31 + Kind("skv"u8, hash));
                hash = unchecked(hash * 31 + Kind("quantity"u8, hash));
                hash = unchecked(hash * 31 + Kind("quantitY"u8, hash));
                hash = unchecked(hash * 31 + Kind("unitPrice"u8, hash));
                hash = unchecked(hash * 31 + Kind("unitPricf"u8, hash));
                return unchecked(hash * 31 + Kind(default, hash));
            }
        }
        """;
}
