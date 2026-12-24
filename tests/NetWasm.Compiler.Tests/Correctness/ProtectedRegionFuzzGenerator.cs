// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;

namespace NetWasm.Compiler.Tests.Correctness;

// A program of random methods from each recorded seed. Run(input) runs every eighth method over many starting states and
// returns a hash of the steps, results and exceptions, which desktop .NET's run decides.
internal sealed class ProtectedRegionFuzzGenerator(IProtectedRegionMethodWriter methods) : IProtectedRegionFuzzGenerator
{
    private const int Inputs = 8;
    private const int Methods = 40;

    public GeneratedCorpusCase Generate(int seed)
    {
        var random = new DeterministicFuzzRandom(unchecked((uint)seed));
        var name = $"ProtectedRegionFuzz{unchecked((uint)seed):X8}";
        var bodies = string.Join("\n\n    ", Enumerable.Range(0, Methods).Select(index => $$"""
            [MethodImpl(MethodImplOptions.NoInlining)]
                private static int M{{index}}(int x) { {{methods.Write(random)}} }
            """));
        var cases = string.Join("\n            ", Enumerable.Range(0, Inputs).Select(input =>
            $"case {input}: " + string.Concat(Enumerable.Range(0, Methods).Where(index => index % Inputs == input)
                .Select(index => $"Each({index}, M{index}); ")) + "break;"));
        return new(name, "ProtectedRegionFuzz", seed, ImmutableDictionary<string, string>.Empty,
            new(name, $"NetWasm.Correctness.Fuzz.{name}", Source(name, bodies, cases), [.. Enumerable.Range(0, Inputs)]));
    }

    private static string Source(string name, string bodies, string cases) => $$"""
        #pragma warning disable
        using System;
        using System.Runtime.CompilerServices;

        namespace NetWasm.Correctness.Fuzz.{{name}};

        public static class EntryPoint
        {
            private static uint _steps, _decisions, _total;
            private static int _rounds;

            private delegate int Body(int x);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void S(int step) => _steps = unchecked((_steps ^ (uint)step) * 16777619u);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool Q()
            {
                _decisions = unchecked(_decisions * 1664525u + 1013904223u);
                return (_decisions >> 28) > 8;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool T(int x) { S(x); return Q(); }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool F() => --_rounds > 0;

            {{bodies}}

            private static void Each(int index, Body body)
            {
                for (var start = 0; start < 24; start++)
                {
                    _steps = 2166136261u;
                    _decisions = (uint)(start * 7919 + index);
                    _rounds = 40;
                    int result;
                    try { result = body(start % 6); }
                    catch (InvalidOperationException) { result = -1; }
                    catch (FormatException) { result = -2; }
                    catch (Exception) { result = -3; }
                    _total = unchecked((_total ^ _steps ^ (uint)result) * 16777619u);
                }
            }

            public static int Trace() => (int)_steps;

            public static int Run(int input)
            {
                _total = 0;
                switch (input)
                {
                    {{cases}}
                }
                return (int)_total;
            }
        }
        """;
}
