// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

// The C# compiler puts the bytes of an array or a span of constants in the assembly, in a field with a name made from them.
public sealed class HotReloadConstantDataTests(HotReloadProgramRunner programs)
{
    private readonly HotReloadEditFollower _edits = new(programs, "HotReloadConstantData");

    public static TheoryData<string, string> Constants() => new()
    {
        { "Sum(new[] { 3, 1, 4, 1, 5 })", "Sum(new[] { 2, 7, 1, 8, 2, 8 })" },
        { "Sum(new long[] { 1, 2, 3, 4, 5, 6, 7, 8, long.MaxValue })", "Sum(new long[] { 1, 2, 3, 4, 5, 6, 7, 8, long.MinValue, 10 })" },
        { "Sum(new double[] { 0.5, 1.5, 2.5, 3.5, 4.5, 5.5, 6.5, 7.5, 8.5 })", "Sum(new double[] { 0.5, 1.5, 2.5, 3.5 })" },
        { "Sum([7, 5, 3, 2])", "Sum([7, 5, 3, 2]) + Sum([1, 1, 2, 3, 5, 8, 13, 21, 34, 55, 89, 144, 233, 377, 610, 987, 1597])" },
        { "Sum(\"constants\"u8)", "Sum(\"other constants\"u8)" },
        { "s_all[value % s_all.Length] + Sum(new long[] { 9, 8, 7, 6 })", "s_all[0] + Sum(new long[] { 9, 8, 7, 6 }) + Sum(new long[] { 9, 8, 7, 5 })" },
    };

    // Each edit brings data of its own, and one that a later edit takes away and brings back has it still.
    [Theory]
    [MemberData(nameof(Constants))]
    public void AreThoseOfTheSource(string first, string second)
    {
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            _edits.Follow(target, first, "last, last, last", Source("0"), Source(first), Source(second), Source($"1000 + {first} + {second}"));
    }

    // Whole: a class with a finalizer.
    [Fact]
    public void AWholeCompileThatFollowsHasThemToo()
    {
        const string Ended = "public sealed class Ended { ~Ended() { } }", First = "Sum([7, 5, 3, 2])", Text = "Sum(\"constants\"u8)";
        foreach (var target in new[] { WasmTarget.Wasm32, WasmTarget.Wasm64 })
            _edits.Follow(target, First, "last, last, whole, last", Source("0"), Source(First), Source($"{First} + {Text}"), Source($"(new Ended() is null ? 1 : 0) + {First} * 2 + {Text}", Ended), Source($"{Text} + Sum([7, 5, 3, 1]) + {First}", Ended));
    }

    private static string Source(string asked, string types = "") => $$"""
        using System;

        {{types}}

        public static class EntryPoint
        {
            private static readonly int[] s_all = [10, 20, 30];
            private static int Sum(int[] values) { var sum = 0; foreach (var value in values) sum = sum * 3 + value; return sum; }
            private static int Sum(long[] values) { var sum = 0L; foreach (var value in values) sum = sum * 3 + value; return (int)(sum ^ sum >> 32); }
            private static int Sum(double[] values) { var sum = 0.0; foreach (var value in values) sum = sum * 3 + value; return (int)sum; }
            private static int Sum(ReadOnlySpan<int> values) { var sum = 0; foreach (var value in values) sum = sum * 3 + value; return sum; }
            private static int Sum(ReadOnlySpan<byte> values) { var sum = 0; foreach (var value in values) sum = sum * 3 + value; return sum; }
            private static int Edit(int value) => {{asked}};
            public static int Run(int value) => Edit(value) + Sum(new[] { 1, 2, 3 }) + Sum(new long[] { 1, 2, 3 }) + Sum(new double[] { 1, 2, 3 }) + Sum((ReadOnlySpan<int>)[4, 5, 6]) + Sum("abc"u8) + s_all[1];
        }
        """;
}
