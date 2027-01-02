// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

namespace NetWasm.Compiler.Tests.Correctness;

// What GC's finalizer methods do with null and with an object whose type has no finalizer, in a program that has a type
// with one.
public sealed class FinalizeArgumentCorpusTests(CorrectnessTestRunner runner)
{
    [Fact]
    public void NullThrowsAndAnObjectWithoutAFinalizerStaysAsItIs() => runner.Run(new("FinalizeArgument", "FinalizeArgument", """
        #nullable disable
        using System;
        using System.Runtime.CompilerServices;

        namespace FinalizeArgument;

        public sealed class Finalizable
        {
            public static int Count;
            ~Finalizable() => Count++;
        }

        public sealed class Plain { public int F = 7; }

        public static class EntryPoint
        {
            public static int Run(int input) => input switch
            {
                0 => Thrown(static () => GC.SuppressFinalize(null)),
                1 => Thrown(static () => GC.ReRegisterForFinalize(null)),
                2 => Thrown(static () => GC.GetGeneration((object)null)),
                3 => Both(new Plain()) is Plain { F: 7 } ? 1 : 0,
                4 => Both(new int[] { 7 }) is int[] { Length: 1 } ? 1 : 0,
                5 => Both("text") is "text" ? 1 : 0,
                6 => Both(7) is 7 ? 1 : 0,
                _ => Both(new Finalizable()) is Finalizable && Finalizable.Count == 0 ? 1 : 0,
            };

            public static int Trace() => 0;
            public static int TraceCount() => 0;

            private static int Thrown(Action call)
            {
                try { call(); return 0; }
                catch (ArgumentNullException exception) { return exception.ParamName == "obj" ? 1 : 2; }
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static object Both(object value)
            {
                GC.ReRegisterForFinalize(value);
                GC.SuppressFinalize(value);
                GC.SuppressFinalize(value);
                return value;
            }
        }
        """, [.. Enumerable.Range(0, 8)]));
}
