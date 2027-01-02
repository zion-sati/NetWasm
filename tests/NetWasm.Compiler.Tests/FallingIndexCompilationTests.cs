// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A loop over a span needs no test of its index where it counts down from below the length, nor where a caller's value waits on
// the stack for the loop's result; one that starts at the length keeps it. ElementAt's search through a filter counts its index
// down in one loop, which reads the elements with no test either.
public sealed class FallingIndexCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Linq;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Backward(ReadOnlySpan<int> values)
            {
                for (var i = values.Length - 1; i >= 0; i--) if (values[i] < 3) return values[i];
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int FromTheLength(ReadOnlySpan<int> values)
            {
                for (var i = values.Length; i >= 0; i--) if (values[i] < 3) return values[i];
                return -1;
            }

            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            private static int First(ReadOnlySpan<int> values)
            {
                for (var i = 0; i < values.Length; i++) if (values[i] % 5 == 4) return values[i];
                return -1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Held(ReadOnlySpan<int> values, int other) => other * First(values);

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int At(List<int> values, int other) => other * values.Where(static value => (value & 1) == 0).ElementAt(2);

            public static int Run(int input)
            {
                var values = new int[input + 10];
                for (var i = 0; i < input + 9; i++) values[i] = i + 1;
                var result = Backward(values) + Held(values, 10) + At([.. values], 100);
                try
                {
                    return result + FromTheLength(values);
                }
                catch (IndexOutOfRangeException)
                {
                    return result + 1000;
                }
            }
        }
        """;

    [Fact]
    public void LoopsThatStayBelowTheLengthNeedNoTest()
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("FallingIndexes", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: FinalWasmOptimization.O3)
        {
            FeatureSwitches = ImmutableDictionary<string, bool>.Empty.Add("System.Linq.Enumerable.IsSizeOptimized", false),
        });

        // The list's own test, of its size against its array, is before At's loop.
        Assert.Equal(["At 1", "Backward 0", "FromTheLength 1", "Held 0"], [.. UnsignedTests(result)]);
        Assert.Equal(1640, CompilerTestSupport.ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32, result.StaticDataEnd));
    }

    private static IEnumerable<string> UnsignedTests(CompilationResult result) =>
        result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Where(static method => method.Method.Definition is { LoopTwinOf: null, Name: "At" or "Backward" or "FromTheLength" or "Held" })
            .Select(static method => $"{method.Method.Definition.Name} {method.ControlFlow.Graph.Blocks
                .Where(block => method.ControlFlow.Graph.ReachableBlocks.Contains(block.Index))
                .SelectMany(static block => block.Instructions)
                .Count(static instruction => IsUnsignedTest(instruction.Operation))}")
            .Order(StringComparer.Ordinal);

    private static bool IsUnsignedTest(CilOperation operation) => operation is
        CilOperation.BranchIfLessThanUnsigned or CilOperation.BranchIfGreaterThanOrEqualUnsigned or
        CilOperation.BranchIfLessThanOrEqualUnsigned or CilOperation.BranchIfGreaterThanUnsigned;
}
