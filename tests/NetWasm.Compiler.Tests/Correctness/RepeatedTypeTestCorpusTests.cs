// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;

namespace NetWasm.Compiler.Tests.Correctness;

// A variable tested for a type twice, against desktop .NET, where something between the tests stores another object in it: a
// finally, by itself, after a using block, around another and in a loop, and a catch. The second test is a test, a declaration
// pattern or a cast, of a local and of an argument.
public sealed class RepeatedTypeTestCorpusTests(CorrectnessTestRunner runner)
{
    [Theory]
    [InlineData(FinalWasmOptimization.O1)]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AVariableStoredBetweenTwoTestsIsTestedAgain(FinalWasmOptimization optimization) =>
        runner.Run(new("RepeatedTypeTest", "NetWasm.Correctness.RepeatedTypeTest", Source, [.. Enumerable.Range(0, 14)])
        {
            Optimization = optimization,
            ExecuteOptimizedWasm = true,
            ReportAllMismatches = true,
        });

    private const string Source = """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.RepeatedTypeTest;

        public static class EntryPoint
        {
            private static int s_steps;

            private sealed class Step : IDisposable { public void Dispose() => s_steps++; }

            public static int Trace() => 0;

            public static int Run(int input)
            {
                object first = "first";
                object second = (input & 1) == 0 ? "second" : 7;
                var text = (input >> 1) switch
                {
                    0 => Test(first, second),
                    1 => Pattern(first, second),
                    2 => Cast(first, second),
                    3 => Nested(first, second),
                    4 => Loop(first, second),
                    5 => Argument(first, second),
                    _ => Caught(first, second),
                };
                var hash = 17;
                foreach (var character in text) hash = unchecked(hash * 31 + character);
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Work() => s_steps++;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Fail() => throw new InvalidOperationException();

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Test(object first, object second)
            {
                var value = first;
                if (value is not string) return "none";
                try { Work(); } finally { value = second; }
                return value is string ? "text " + value : "other " + value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Pattern(object first, object second)
            {
                var value = first;
                if (value is not string) return "none";
                using (new Step()) { }
                try { Work(); } finally { value = second; }
                return value is string text ? "text " + text : "other " + value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Cast(object first, object second)
            {
                var value = first;
                if (value is not string) return "none";
                try { Work(); } finally { value = second; }
                try { return "text " + ((string)value).Length; } catch (InvalidCastException) { return "no text"; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Nested(object first, object second)
            {
                var value = first;
                if (value is not string) return "none";
                try { try { Work(); } finally { value = second; } } finally { Work(); }
                return value is string text ? "text " + text : "other " + value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Loop(object first, object second)
            {
                var value = first;
                if (value is not string) return "none";
                var length = 0;
                for (var index = 0; index < 3; index++)
                {
                    try { Work(); } finally { if (index == 1) value = second; }
                    if (value is not string text) return "other " + index + value;
                    length = length * 10 + text.Length;
                }
                return "text " + length;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Argument(object value, object second)
            {
                if (value is not string) return "none";
                using (new Step()) { }
                try { Work(); } finally { value = second; }
                return value is string text ? "text " + text : "other " + value;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string Caught(object first, object second)
            {
                var value = first;
                if (value is not string) return "none";
                try { Fail(); } catch (InvalidOperationException) { value = second; }
                return value is string text ? "text " + text : "other " + value;
            }
        }
        """;
}
