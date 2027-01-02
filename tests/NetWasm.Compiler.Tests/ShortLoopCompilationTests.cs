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
            private static int SumsUpToThreeByIndex(int[] numbers)
            {
                var (sum, index) = (0, 0);
                for (; index <= numbers.Length - 4; index += 4) sum ^= numbers[index] ^ numbers[index + 1] ^ numbers[index + 2] ^ numbers[index + 3];
                for (; index < numbers.Length; index++) sum = checked(sum + numbers[index]);
                return sum;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int SumsUpToFourByIndex(int[] numbers)
            {
                var (sum, index) = (0, 0);
                for (; index <= numbers.Length - 5; index += 4) sum ^= numbers[index] ^ numbers[index + 1] ^ numbers[index + 2] ^ numbers[index + 3];
                for (; index < numbers.Length; index++) sum = checked(sum + numbers[index]);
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

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void FlipsOneLong(Span<long> span)
            {
                while (span.Length >= 2)
                {
                    span[0] = span[1];
                    span = span.Slice(2);
                }
                for (var index = 0; index < span.Length; index++) span[index] = span[index] ^ 3;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static void FlipsUpToThreeLongs(Span<long> span)
            {
                while (span.Length >= 4)
                {
                    span[0] = span[3];
                    span = span.Slice(4);
                }
                for (var index = 0; index < span.Length; index++) span[index] = span[index] ^ 3;
            }

            public static int Run(int input)
            {
                var numbers = new int[input];
                var longs = new long[input];
                TriplesUpToThree(numbers);
                TriplesUpToFour(numbers);
                FlipsOneLong(longs);
                FlipsUpToThreeLongs(longs);
                return SumsUpToThreeByIndex(numbers) + SumsUpToFourByIndex(numbers) + (int)longs[0];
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
            ["FlipsUpToThreeLongs", "SumsUpToFourByIndex", "TriplesUpToFour"],
            program.Methods.Values
                .Where(static method => method.Method.DeclaringType.FullName == "EntryPoint" &&
                    method.Body.Instructions.Any(static instruction => instruction.Operand is CilOperand.MethodInstance
                    {
                        Value: { DeclaringType.FullName: "System.Runtime.Intrinsics.Vector128", Definition.Name: "LoadUnsafe" },
                    }))
                .Select(static method => method.Method.Definition.Name).Distinct().Order(StringComparer.Ordinal));
    }
}
