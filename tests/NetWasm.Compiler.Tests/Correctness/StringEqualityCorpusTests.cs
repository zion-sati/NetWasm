// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests.Correctness;

// Strings of every length up to two rounds of the comparison and every kind of rest, against desktop .NET: equal ones that are two
// objects, with other objects behind them in memory, and those that differ in one character, at each place and in either of its bytes.
public sealed class StringEqualityCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void EveryLengthAndPlaceMatchesDesktop(FinalWasmOptimization optimization) =>
        runner.Run(new("StringEquality", "NetWasm.Correctness.StringEquality", Source, [.. Enumerable.Range(0, 26), 100])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
        using System;
        namespace NetWasm.Correctness.StringEquality;

        public static class EntryPoint
        {
            public static int Trace() => 0;

            // How many of the pairs are equal: the two copies, and none of those that differ.
            public static int Run(int length)
            {
                var characters = new char[length];
                for (var at = 0; at < length; at++) characters[at] = (char)('a' + at * 7 % 26);
                var one = new string(characters);
                var after = new object[] { new int[] { -1, -1, -1, -1 }, "x" + length };
                var two = new string(characters);
                var equal = one == two ? 1000 : 0;
                if (two.Equals(one) && one.Equals((object)two)) equal += 1000;
                for (var at = 0; at < length; at++)
                {
                    characters[at] ^= (char)1;
                    if (one == new string(characters)) equal += 1 + at;
                    characters[at] ^= (char)0x101;
                    if (string.Equals(new string(characters), one)) equal += 1 + at;
                    characters[at] ^= (char)0x100;
                }
                return after.Length == 2 ? equal : -1;
            }
        }
        """;
}
