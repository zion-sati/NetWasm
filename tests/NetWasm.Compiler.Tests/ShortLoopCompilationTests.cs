// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// The loop behind code that works through whole vectors itself runs fewer iterations than a vector holds, so it gets no vector
// loop, which would only add code. One that may run more does.
public sealed class ShortLoopCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumsUpToThree(ReadOnlySpan<int> span)
            {
                var sum = 0;
                while (span.Length >= 4)
                {
                    sum = checked(sum + (span[0] ^ span[1] ^ span[2] ^ span[3]));
                    span = span.Slice(4);
                }
                foreach (var value in span) sum = checked(sum + value);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumsUpToFour(ReadOnlySpan<int> span)
            {
                var sum = 0;
                while (span.Length >= 5)
                {
                    sum = checked(sum + (span[0] ^ span[1] ^ span[2] ^ span[3]));
                    span = span.Slice(4);
                }
                foreach (var value in span) sum = checked(sum + value);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long SumsOneLong(ReadOnlySpan<long> span)
            {
                var sum = 0L;
                while (span.Length >= 2)
                {
                    sum = checked(sum + (span[0] ^ span[1]));
                    span = span.Slice(2);
                }
                foreach (var value in span) sum = checked(sum + value);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static long SumsUpToThreeLongs(ReadOnlySpan<long> span)
            {
                var sum = 0L;
                while (span.Length >= 4)
                {
                    sum = checked(sum + (span[0] ^ span[1] ^ span[2] ^ span[3]));
                    span = span.Slice(4);
                }
                foreach (var value in span) sum = checked(sum + value);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void TriplesUpToThree(Span<int> span)
            {
                while (span.Length >= 4)
                {
                    span[0] = span[3];
                    span = span.Slice(4);
                }
                for (var index = 0; index < span.Length; index++) span[index] = span[index] * 3;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void TriplesUpToFour(Span<int> span)
            {
                while (span.Length >= 5)
                {
                    span[0] = span[3];
                    span = span.Slice(4);
                }
                for (var index = 0; index < span.Length; index++) span[index] = span[index] * 3;
            }

            public static int Run(int input)
            {
                var numbers = new int[input];
                var longs = new long[input];
                TriplesUpToThree(numbers);
                TriplesUpToFour(numbers);
                return SumsUpToThree(numbers) + SumsUpToFour(numbers) + (int)(SumsOneLong(longs) + SumsUpToThreeLongs(longs));
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void OnlyLoopsThatCanFillAVectorGetOne(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ShortLoops" + optimization, Source);

        var program = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "EntryPoint", "Run", [], Optimization: optimization)).Program;

        Assert.Equal(
            ["SumsUpToFour", "SumsUpToThreeLongs", "TriplesUpToFour"],
            program.Methods.Values
                .Where(static method => method.Method.DeclaringType.FullName == "EntryPoint" &&
                    method.Body.Instructions.Any(static instruction => instruction.Operand is CilOperand.MethodInstance
                    {
                        Value: { DeclaringType.FullName: "System.Runtime.Intrinsics.Vector128", Definition.Name: "LoadUnsafe" },
                    }))
                .Select(static method => method.Method.Definition.Name).Distinct().Order(StringComparer.Ordinal));
    }
}
