// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// GetType() on a value of a type parameter, whose call names the argument the program gave it.
public sealed class ConstrainedGetTypeCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void AValueOfATypeParameterAnswersWithItsBoxsType() => runner.Run(new("ConstrainedGetType", "ConstrainedGetType", """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;

        namespace ConstrainedGetType;

        public struct Plain { public int F; }

        public static class EntryPoint
        {
            public static int Run(int input) => input switch
            {
                0 => Of<int?>(5),
                1 => Of<int?>(null),
                2 => Of<Plain?>(new Plain { F = 1 }),
                3 => Of<Plain?>(null),
                4 => Of(new Plain { F = 1 }),
                5 => Of(5),
                6 => Of("text"),
                7 => Of<string>(null),
                _ => InPlace(),
            };

            public static int Trace() => 0;
            public static int TraceCount() => 0;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Of<T>(T value)
            {
                try { return Number(value.GetType()); }
                catch (NullReferenceException) { return -1; }
            }

            // The call takes the address of the value itself, with other values below it on the stack.
            private static int InPlace()
            {
                var values = new int?[] { 3, null };
                return 100 * values.Length + Number(TypeAt(values, 0));
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static Type TypeAt<T>(T[] values, int index) => values[index].GetType();

            private static int Number(Type type) =>
                type == typeof(int) ? 1 : type == typeof(Plain) ? 2 : type == typeof(string) ? 3 : type == typeof(int?) ? 4 : type == typeof(Plain?) ? 5 : 6;
        }
        """, [.. Enumerable.Range(0, 9)]));
}
