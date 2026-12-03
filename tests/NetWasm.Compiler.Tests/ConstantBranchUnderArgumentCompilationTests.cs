// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// An unsigned branch on two locals that hold constants, under a call's 0 argument: constant branch folding decided the
// branch, then took the 0 left on the stack for the operand of x <u 0 and turned its push into a pop, so the method
// failed validation (NW1002, stack underflow) at every level that folds branches. ImageSharp's
// ProcessDefineHuffmanTablesMarker reached it at O1 and O3 through inlining. The program answers as on desktop.
public sealed class ConstantBranchUnderArgumentCompilationTests
{
    public static TheoryData<bool, FinalWasmOptimization> Cases()
    {
        var cases = new TheoryData<bool, FinalWasmOptimization>();
        foreach (var optimization in new[]
            { FinalWasmOptimization.None, FinalWasmOptimization.O1, FinalWasmOptimization.O3, FinalWasmOptimization.Oz })
        {
            cases.Add(false, optimization);
            cases.Add(true, optimization);
        }
        return cases;
    }

    [Theory]
    [MemberData(nameof(Cases))]
    public void ABranchOnConstantsUnderAZeroArgumentKeepsTheArgument(bool optimize, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);
        var name = $"ConstantBranchUnderArgument{optimization}{(optimize ? "Release" : "Debug")}";

        var result = executor.Execute(new CompilationScenario(
            name,
            Source,
            "ConstantBranchUnderArgument.EntryPoint",
            optimize,
            WasmTarget.Wasm32,
            41,
            [])
        {
            Optimization = optimization,
        });

        Assert.Equal(Assert.Single(InProcessDesktopResults.Of(Source, name + "Desktop", "ConstantBranchUnderArgument.EntryPoint")), result);
    }

    private const string Source = """
        using System.Runtime.CompilerServices;
        namespace ConstantBranchUnderArgument;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            static int Use(int zero, int value) => zero * 31 + value;

            [MethodImpl(MethodImplOptions.NoInlining)]
            static int Compare(int x)
            {
                int low = 1, high = 16;
                return Use(0, (uint)low < (uint)high ? x : -x) +
                    Use(0, (uint)high >= (uint)low ? x : 3 * x) +
                    Use(0, (uint)high < (uint)low ? x : 5 * x) +
                    Use(0, (uint)low >= (uint)high ? x : 7 * x);
            }

            public static int Run(int input) => Compare(input);

            public static int[] Results() => new[] { Run(41) };
        }
        """;
}
