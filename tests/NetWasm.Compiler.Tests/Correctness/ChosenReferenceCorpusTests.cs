// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// `(first ? ref a : ref b)`, written and read where the two paths meet: what follows may not assume either variable.
public sealed class ChosenReferenceCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O0, "Release-Wasm32-Direct-Linked")]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm32-Direct-Linked")]
    [InlineData(FinalWasmOptimization.O3, "Release-Wasm64-Direct-Linked")]
    [InlineData(FinalWasmOptimization.Oz, "Release-Wasm32-Direct-Linked")]
    public void EachPathKeepsItsOwnVariable(FinalWasmOptimization optimization, string cell) =>
        runner.Run(new($"ChosenReference{optimization}", "NetWasm.Correctness.ChosenReference", Source, [0, 1, 2, 3])
        {
            Optimization = optimization,
            ReportAllMismatches = true,
            Matrix = new(CorpusMatrixProfile.Extended, cell, CorpusExecutionBackend.Linked),
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.ChosenReference;
        public enum Color : byte { Red, Green = 7 }
        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Reset<T>(bool first, T x, T y)
            {
                T a = x, b = y;
                (first ? ref a : ref b) = default;
                return a.GetHashCode() * 31 + b.GetHashCode();
            }
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Length(bool first, ReadOnlySpan<char> p, ReadOnlySpan<char> q) => (first ? ref p : ref q).Length;
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Empty(bool first, ReadOnlySpan<char> p, ReadOnlySpan<char> q) => (first ? ref q : ref p).IsEmpty;

            public static int Trace() => 0;

            public static int Run(int input)
            {
                var first = (input & 1) != 0; var s = 17;
                s = s * 31 + Reset(first, 3 + input, 5); s = s * 31 + Reset(first, 'a', 'b'); s = s * 31 + Reset(first, true, true);
                s = s * 31 + Reset(first, Color.Green, Color.Green); s = s * 31 + Reset(first, 9L, 11L + input);
                s = s * 31 + Length(first, default, "abc"); s = s * 31 + (Empty(first, default, "abc") ? 1 : 2);
                return s;
            }
        }
        """;
}
