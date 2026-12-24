// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A checked 32-bit multiply (mul.ovf, mul.ovf.un) throws OverflowException exactly when desktop .NET does: at the
// edges of int and uint, with a constant operand of either sign, and with the program's input as an operand. The
// emitter checks a 32-bit product with a 64-bit multiply of the extended operands, not by dividing it back. Every
// result is desktop .NET 11's.
public sealed class CheckedMultiplyCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Signed(int a, int b) => checked(a * b);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static uint Unsigned(uint a, uint b) => checked(a * b);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Triple(int a) => checked(a * 3);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int NegativeSeven(int a) => checked(a * -7);

            public static int Run(int input)
            {
                int[] edges =
                [
                    0, 1, -1, 2, -2, 3, -3, 46340, 46341, -46340, -46341, 65535, 65536, -65536, 715827882, 715827883,
                    -715827882, -715827883, 306783378, 306783379, -306783378, -306783379, int.MaxValue, int.MinValue,
                    int.MaxValue / 2, int.MinValue / 2, input, -input,
                ];
                var hash = 17;
                var overflows = 0;
                foreach (var a in edges)
                {
                    foreach (var b in edges)
                    {
                        try { hash = unchecked(hash * 31 + Signed(a, b)); }
                        catch (OverflowException) { overflows++; hash = unchecked(hash * 31 + 1); }
                        try { hash = unchecked(hash * 31 + (int)Unsigned((uint)a, (uint)b)); }
                        catch (OverflowException) { overflows++; hash = unchecked(hash * 31 + 2); }
                    }
                    try { hash = unchecked(hash * 31 + Triple(a)); }
                    catch (OverflowException) { overflows++; hash = unchecked(hash * 31 + 3); }
                    try { hash = unchecked(hash * 31 + NegativeSeven(a)); }
                    catch (OverflowException) { overflows++; hash = unchecked(hash * 31 + 4); }
                }
                return unchecked(hash * 31 + overflows);
            }
        }
        """;

    public static TheoryData<WasmTarget, FinalWasmOptimization> Builds() => new()
    {
        { WasmTarget.Wasm32, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm64, FinalWasmOptimization.O3 },
        { WasmTarget.Wasm32, FinalWasmOptimization.Oz },
        { WasmTarget.Wasm32, FinalWasmOptimization.None },
        { WasmTarget.Wasm64, FinalWasmOptimization.None },
    };

    // Desktop .NET 11's results.
    private static readonly (int Input, int Expected)[] Cases =
        [(0, -1362502270), (1, 1770351166), (7, -265340366), (46341, -589620864), (-715827883, 2001590566),
            (2147483647, 1170905254), (-2147483648, 1109332136)];

    [Theory]
    [MemberData(nameof(Builds))]
    public void CheckedMultipliesOverflowAsOnDesktop(WasmTarget target, FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource($"CheckedMultiply_{target}_{preset}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: preset));

        foreach (var (input, expected) in Cases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }
}
