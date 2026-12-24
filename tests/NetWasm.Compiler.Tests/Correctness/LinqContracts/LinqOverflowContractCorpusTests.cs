// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness.LinqContracts;

// Sums that pass the limit of their type throw, wherever in the source it happens, and ones that only come close or whose
// lambda wraps do not; floating point sums run to infinity. The arrays are too short for the vectorized sums, whose
// overflow depends on the width of the vectors, except where every element overflows.
public sealed class LinqOverflowContractCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void ASumOrCountAtTheLimitEndsAsOnDesktop() => runner.Run(LinqContractFixture.Create("Overflow", Cases()));

    private static string Cases()
    {
        (string Name, string Type, string Data)[] sums =
        [
            ("IntAtTheLimit", "int", "int.MaxValue, 0, 0"),
            ("IntPastTheLimit", "int", "int.MaxValue, 1"),
            ("IntPastAndBack", "int", "int.MaxValue, 1, -5"),
            ("IntBelow", "int", "int.MinValue, 0, -1"),
            ("IntCancels", "int", "int.MaxValue, -1, 1, int.MinValue"),
            ("LongAtTheLimit", "long", "long.MaxValue, 0"),
            ("LongPastTheLimit", "long", "long.MaxValue, 1"),
            ("LongBelow", "long", "long.MinValue, -1"),
            ("IntOrNull", "int?", "int.MaxValue, null, 1"),
            ("IntOrNullNone", "int?", "null, null"),
            ("Decimal", "decimal", "decimal.MaxValue, 1"),
        ];
        var cases =
            from sum in sums
            from source in (LinqPart[])
            [
                new("Array", "{0}"), new("List", "new List<{1}>({0})"), new("Where", "{0}.Where(x => true)"),
                new("Select", "{0}.Select(x => x)"), new("Iterator", "Each({0})"),
            ]
            let data = $"new {sum.Type}[] {{ {sum.Data} }}"
            let text = source.Put(data).Replace("{1}", sum.Type, StringComparison.Ordinal)
            select $$"""
                    public static void {{sum.Name}}{{source.Name}}() => Log.Result((long)({{text}}.Sum(){{(sum.Type.EndsWith('?') ? " ?? -1" : "")}} / 2));
                    public static void {{sum.Name}}{{source.Name}}Of() => Log.Result((long)({{text}}.Sum(x => x){{(sum.Type.EndsWith('?') ? " ?? -1" : "")}} / 2));
                """;
        return $$"""
            using System;
            using System.Collections.Generic;
            using System.Linq;

            namespace NetWasm.Correctness.LinqContracts.Overflow;

            public static class Cases
            {
                private static IEnumerable<T> Each<T>(T[] source) { foreach (var x in source) yield return x; }

            {{string.Join("\n", cases)}}

                public static void ALongArrayWhereEveryElementOverflows()
                {
                    var data = new int[100];
                    Array.Fill(data, int.MaxValue);
                    Log.Result(data.Sum());
                }

                public static void ALongArrayThatFits()
                {
                    var data = new int[100];
                    Array.Fill(data, 21474836);
                    Log.Result(data.Sum());
                    Log.Result(data.Where(x => x > 0).Sum());
                }

                public static void TheLambdaWrapsAndTheSumDoesNot()
                {
                    int[] data = [int.MaxValue, 3];
                    Log.Result(data.Sum(x => unchecked(x * 2)));
                    Log.Result(data.Select(x => unchecked(x + 1)).Sum());
                }

                public static void TheLambdaOverflows()
                {
                    foreach (var x in new Tracked(1, int.MaxValue, 3).Select(x => checked(x + 1))) Log.Body(x);
                }

                public static void TheSourceIsClosedWhenASumOverflows() => Log.Result(new Tracked(1, int.MaxValue, 3).Where(x => x > 0).Sum());

                public static void WhatOverflowsWasReadInOrder() => Log.Result(new Tracked(5, int.MaxValue, 3).Sum(x => Ask.Next(x) - 1));

                public static void FloatingPointSums()
                {
                    Log.Result(BitConverter.DoubleToInt64Bits(new[] { double.MaxValue, double.MaxValue }.Sum()));
                    Log.Result(BitConverter.DoubleToInt64Bits(new[] { 1e16, 1, -1e16 }.Sum()));
                    Log.Result(BitConverter.DoubleToInt64Bits(new[] { -0d }.Sum()));
                    Log.Result(BitConverter.SingleToInt32Bits(new[] { float.MaxValue, float.MaxValue, -float.MaxValue }.Sum()));
                    Log.Result(BitConverter.SingleToInt32Bits(new[] { 0.1f, 0.2f, 0.3f }.Where(x => x > 0).Sum()));
                }
            }
            """;
    }
}
