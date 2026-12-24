// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// NetWasm runs .NET's invariant globalization mode, where an ordinal ignore-case search for a value that starts with
// ASCII takes the vectorized search of ICU mode (no other character upper-cases onto an ASCII one there) and any other
// value the invariant casing's scalar search. Both must give desktop .NET 11's answers with InvariantGlobalization
// (11.0.101): searches over letters in both cases, the dotless and dotted i, the long s, the Kelvin and Angstrom signs,
// the sharp s, a Deseret surrogate pair in both cases and lone surrogates, through ReadOnlySpan, string.IndexOf with and
// without a range, and Contains. ICU mode answers differently, so the sweep tells the two casings apart.
public sealed class OrdinalIgnoreCaseSearchSweepCompilationTests
{
    [Theory]
    [InlineData(WasmTarget.Wasm32, false, 0, -913792988)]
    [InlineData(WasmTarget.Wasm32, true, 0, -913792988)]
    [InlineData(WasmTarget.Wasm32, true, 1, -204176687)]
    [InlineData(WasmTarget.Wasm32, true, 2, -2101822728)]
    [InlineData(WasmTarget.Wasm64, false, 1, -204176687)]
    [InlineData(WasmTarget.Wasm64, true, 2, -2101822728)]
    public void SearchesMatchInvariantDesktop(WasmTarget target, bool optimize, int input, int expected)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);

        Assert.Equal(expected, executor.Execute(new CompilationScenario(
            $"OrdinalIgnoreCaseSearchSweep_{target}_{optimize}_{input}",
            Source,
            "EntryPoint",
            optimize,
            target,
            input,
            [])));
    }

    private const string Source = """
        using System;

        public static class EntryPoint
        {
            // Letters in both cases, characters near them (dotless and dotted i, long s, the Kelvin and Angstrom signs, sharp
            // s), others that change case, a surrogate pair in both cases (Deseret) and lone surrogates.
            private const string Alphabet =
                "aAbBiIkKsSzZ09- ıİſKÅåÅΩωßẞ𐐀𐐨𐐀";

            public static int Run(int input)
            {
                var state = (uint)(input * 7919 + 1);
                uint Next()
                {
                    state ^= state << 13;
                    state ^= state >> 17;
                    state ^= state << 5;
                    return state;
                }
                char Pick() => Alphabet[(int)(Next() % (uint)Alphabet.Length)];
                char Flip(char c) => char.IsUpper(c) ? char.ToLowerInvariant(c) : char.ToUpperInvariant(c);

                var hash = 17;
                var source = new char[48];
                var value = new char[8];
                for (var round = 0; round < 40000; round++)
                {
                    var sourceLength = (int)(Next() % 49);
                    for (var i = 0; i < sourceLength; i++) source[i] = Pick();
                    var valueLength = 1 + (int)(Next() % 8);
                    var copy = sourceLength >= valueLength && Next() % 2 == 0;
                    var start = copy ? (int)(Next() % (uint)(sourceLength - valueLength + 1)) : 0;
                    for (var i = 0; i < valueLength; i++)
                    {
                        var c = copy ? source[start + i] : Pick();
                        value[i] = Next() % 3 == 0 ? Flip(c) : c;
                    }
                    // Half the values start with ASCII, so both searches run often.
                    if (Next() % 2 == 0) value[0] = "aKs9 z"[(int)(Next() % 6)];
                    var sourceSpan = new ReadOnlySpan<char>(source, 0, sourceLength);
                    var valueSpan = new ReadOnlySpan<char>(value, 0, valueLength);
                    var text = new string(sourceSpan);
                    var pattern = new string(valueSpan);
                    hash = unchecked(hash * 31 + sourceSpan.IndexOf(valueSpan, StringComparison.OrdinalIgnoreCase));
                    hash = unchecked(hash * 31 + text.IndexOf(pattern, StringComparison.OrdinalIgnoreCase));
                    hash = unchecked(hash * 31 + (text.Contains(pattern, StringComparison.OrdinalIgnoreCase) ? 1 : 0));
                    if (sourceLength > 2)
                        hash = unchecked(hash * 31 + text.IndexOf(pattern, 1, sourceLength - 2, StringComparison.OrdinalIgnoreCase));
                }
                return hash;
            }
        }
        """;
}
