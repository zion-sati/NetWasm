// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Text.RegularExpressions;
using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// A division whose divisor a branch on its argument has already found non-zero divides without checking it, at
// every level that eliminates integer checks: `if (divisor != 0) value / divisor`, CanonicalAbi's
// `elementSize != 0 && length > nuint.MaxValue / elementSize` and a Math.DivRem past `if (divisor == 0) return`.
// A division with no test, one whose divisor is stored after the test, one on the zero edge and one whose divisor a
// finally stores between the try and the division keep the check and throw as desktop .NET does. A program whose
// every division is guarded reaches no DivideByZeroException.
public sealed class GuardedDivisionCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static uint Unsigned(uint value, uint divisor)
            {
                if (divisor != 0) return value / divisor;
                return 7;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool TooLong(nuint length, nuint elementSize) => elementSize != 0 && length > nuint.MaxValue / elementSize;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static ulong DivRem(ulong value, ulong divisor)
            {
                if (divisor == 0) return 11;
                var (quotient, remainder) = Math.DivRem(value, divisor);
                return quotient * 1000 + remainder;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static uint Unguarded(uint value, uint divisor) => value / divisor;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static uint StoredAfter(uint value, uint divisor)
            {
                if (divisor != 0)
                {
                    divisor = value & 1;
                    return value / divisor;
                }
                return 7;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static uint ZeroEdge(uint value, uint divisor)
            {
                if (divisor == 0) return value / divisor;
                return 7;
            }

            private static int s_touched;

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void Touch(uint value) => s_touched += (int)value;

            // A finally runs between the try's leave and the division.
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static uint FinallyStore(uint value, uint divisor)
            {
                if (divisor != 0)
                {
                    try
                    {
                        Touch(value);
                    }
                    finally
                    {
                        divisor = value & 1;
                    }
                    return value / divisor;
                }
                return 7;
            }

            public static int Run(int input)
            {
                var x = (uint)input;
                long total = Unsigned(1000 + x, x) + Unsigned(1000 + x, x + 3) * 3L;
                total += (TooLong(x * 1_000_000, x) ? 5 : 0) + (TooLong(nuint.MaxValue - x, x + 2) ? 50 : 0);
                total += (long)(DivRem(123_456 + x, x) % 1_000_000) + (long)(DivRem(123_456 + x, x + 9) % 1_000_000);
                try { total += Unguarded(100 + x, x) * 7L; } catch (DivideByZeroException) { total += 100_000; }
                try { total += StoredAfter(100 + x, x + 1) * 11L; } catch (DivideByZeroException) { total += 200_000; }
                try { total += ZeroEdge(100 + x, x) * 13L; } catch (DivideByZeroException) { total += 400_000; }
                try { total += FinallyStore(100 + x, x + 1) * 17L; } catch (DivideByZeroException) { total += 800_000; }
                return (int)(total % 1_000_000_007);
            }
        }
        """;

    private const string GuardedOnlySource = """
        using System;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static uint Unsigned(uint value, uint divisor)
            {
                if (divisor != 0) return value / divisor;
                return 7;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static bool TooLong(nuint length, nuint elementSize) => elementSize != 0 && length > nuint.MaxValue / elementSize;

            public static int Run(int input) =>
                (int)Unsigned(1000 + (uint)input, (uint)input) + (TooLong((nuint)input, (nuint)input) ? 1 : 0);
        }
        """;

    // As desktop .NET computes them.
    private static readonly (int Input, int Expected)[] Cases =
        [(0, 2218070), (1, 807434), (2, 1953604), (5, 1513814), (40, 1607292)];

    private static readonly string[] Guarded = ["Unsigned", "TooLong", "DivRem"];
    private static readonly string[] Checked = ["Unguarded", "StoredAfter", "ZeroEdge", "FinallyStore"];

    [Theory]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O0)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.O3)]
    [InlineData(WasmTarget.Wasm32, FinalWasmOptimization.Oz)]
    [InlineData(WasmTarget.Wasm64, FinalWasmOptimization.O3)]
    public void ADivisorABranchFoundNonZeroIsNotChecked(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, $"GuardedDivision_{target}_{optimization}", Source, target, optimization);

        var printed = Print(assets, result);
        foreach (var name in Guarded)
        {
            // O0 eliminates no integer check.
            Assert.True(optimization == FinalWasmOptimization.O0 == Throws(printed, name), name);
        }
        foreach (var name in Checked)
        {
            Assert.True(Throws(printed, name), name);
        }
        foreach (var (input, expected) in Cases)
        {
            Assert.Equal(expected,
                ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, input, target, result.StaticDataEnd));
        }
    }

    [Theory]
    [InlineData(FinalWasmOptimization.O0, true)]
    [InlineData(FinalWasmOptimization.O3, false)]
    [InlineData(FinalWasmOptimization.Oz, false)]
    public void OnlyGuardedDivisionsReachNoDivideByZeroException(FinalWasmOptimization optimization, bool reached)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, $"GuardedOnly_{optimization}", GuardedOnlySource, WasmTarget.Wasm32, optimization);

        var types = result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Select(static body => body.Method.DeclaringType.FullName)
            .ToHashSet(StringComparer.Ordinal);
        Assert.Equal(reached, types.Contains("System.DivideByZeroException"));
        Assert.Equal(7, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32, result.StaticDataEnd));
        Assert.Equal(1001, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 1, WasmTarget.Wasm32, result.StaticDataEnd));
    }

    private static CompilationResult Compile(TestAssets assets, string name, string source, WasmTarget target,
        FinalWasmOptimization optimization) =>
        NetWasmCompiler.Compile(new CompilerOptions(
            assets.CompileOptimizedSource(name, source), [assets.CoreLib], "EntryPoint", "Run", [],
            Target: target, Optimization: optimization));

    private static bool Throws(string printed, string name) =>
        Function(printed, $"EntryPoint::{name}").Contains("call $managed.throw", StringComparison.Ordinal);

    private static string Print(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, "application.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return printed.StandardOutput;
    }

    private static string Function(string printed, string name)
    {
        var function = Regex.Match(printed,
            $@"\(func \${Regex.Escape(name)}\b.*?(?=\n  \(func |\n  \(type |\z)", RegexOptions.Singleline);
        Assert.True(function.Success, $"{name} was not emitted.");
        return function.Value;
    }
}
