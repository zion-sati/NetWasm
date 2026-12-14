// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// Grisu3 multiplies its DiyFp values through a static method that takes their significands and exponents, so no DiyFp
// needs an address and double.ToString's frame stays small. The digits must still be desktop's, for shortest round-trip
// and fixed-precision formats alike, including where Grisu3 gives up and Dragon4 decides.
public sealed class Grisu3FormattingCompilationTests
{
    private const string Source = """
        using System;
        using System.Globalization;
        using System.Runtime.CompilerServices;

        public static class Walks
        {
            // Shortest round-trip ("R", "G") and fixed precision ("E", "G" with digits) run Grisu3, and Dragon4 where it
            // cannot decide; both must give desktop's digits.
            private static readonly string[] Formats = ["R", "G", "G5", "G17", "E3", "E16", "F2", "N4"];

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Hash(int seed)
            {
                var state = 0x9E3779B97F4A7C15UL ^ (ulong)seed;
                var hash = 17;
                for (var index = 0; index < 400; index++)
                {
                    state ^= state << 13;
                    state ^= state >> 7;
                    state ^= state << 17;
                    // Every exponent and sign, and some short decimals whose shortest form is short.
                    var value = index % 4 == 3 ? (double)(long)(state % 100000) / 1000 : BitConverter.UInt64BitsToDouble(state);
                    if (double.IsNaN(value))
                    {
                        continue;
                    }
                    var text = value.ToString(Formats[index % Formats.Length], CultureInfo.InvariantCulture);
                    foreach (var character in text)
                    {
                        hash = hash * 31 + character;
                    }
                    if (index % 8 == 0 && double.Parse(value.ToString("R", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture) != value)
                    {
                        return -index;
                    }
                }
                return hash;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int Known(int input)
            {
                var invariant = CultureInfo.InvariantCulture;
                string[] texts =
                [
                    (0.1 * input).ToString(invariant), (1.0 / 3 + input).ToString("R", invariant), (Math.PI * input).ToString("E10", invariant),
                    (double.Epsilon * input).ToString(invariant), (double.MaxValue / (input + 1)).ToString(invariant), (5e-324 * (input + 1)).ToString("G17", invariant),
                    (123456.789 * input).ToString("F2", invariant), (1e21 * input).ToString(invariant),
                ];
                var hash = 0;
                foreach (var text in texts)
                {
                    foreach (var character in text)
                    {
                        hash = hash * 31 + character;
                    }
                }
                return hash;
            }
        }

        public static class EntryPoint
        {
            public static int Run(int input) => input < 10 ? Walks.Hash(input) : Walks.Known(input);
        }
        """;

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.None)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void DoublesFormatAsDesktopDoes(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("Grisu3Formatting", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        // As desktop .NET computes them: hashes of the formatted text of 400 doubles per seed, then of known values.
        foreach (var (input, expected) in new[]
        {
            (0, 1528452227), (1, -1479175034), (2, -1422891730), (7, 458394117), (10, -1260919540), (11, -528723332),
            (13, -102890612),
        })
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }
}
