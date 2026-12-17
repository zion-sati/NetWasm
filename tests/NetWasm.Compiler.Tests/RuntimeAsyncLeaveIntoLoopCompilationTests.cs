// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

// DataAnnotations' Validator.GetValidationErrorsAsync failed every O0 build that reached it (NW1011, "Executing leave
// block ... has no active structured continuation"): inside a try/finally, a foreach over a List ends in a leave to a
// while loop's condition, and the loop awaits inside a try/catch. Desktop .NET 11 returns 102.
public sealed class RuntimeAsyncLeaveIntoLoopCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Threading.Tasks;

        namespace LeaveIntoLoop;

        public static class EntryPoint
        {
            private static async Task<int> Work(int n)
            {
                await Task.CompletedTask;
                if (n == 3) throw new InvalidOperationException();
                return n;
            }

            private static async Task<int> Sum(List<int> inputs)
            {
                var sum = 0;
                var tasks = new List<Task<int>>();
                try
                {
                    foreach (var input in inputs) tasks.Add(Work(input));
                    while (tasks.Count > 0)
                    {
                        var completed = tasks[0];
                        tasks.RemoveAt(0);
                        int result;
                        try
                        {
                            result = await completed;
                        }
                        catch (InvalidOperationException)
                        {
                            result = -1;
                        }
                        sum += result;
                    }
                }
                finally
                {
                    sum += 100;
                }
                return sum;
            }

            public static int Run(int input) => Sum(new List<int> { 1, 2, input }).GetAwaiter().GetResult();
        }
        """;

    public static TheoryData<bool, WasmTarget, FinalWasmOptimization> Cases() => new()
    {
        { false, WasmTarget.Wasm32, FinalWasmOptimization.O0 },
        { true, WasmTarget.Wasm32, FinalWasmOptimization.O0 },
        { false, WasmTarget.Wasm64, FinalWasmOptimization.O0 },
        { true, WasmTarget.Wasm32, FinalWasmOptimization.Oz },
        { true, WasmTarget.Wasm64, FinalWasmOptimization.O3 },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void AnAwaitInALoopALeaveEntersCompiles(bool optimize, WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSourceWithCompiler($"LeaveIntoLoop{optimize}{target}{optimization}", Source,
            TestAssets.RepositorySdkVersion, "latest", optimize: optimize, features: ["runtime-async=on"]);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "LeaveIntoLoop.EntryPoint", "Run", [], Target: target, Optimization: optimization));
        Assert.Equal(102, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 3, target,
            result.StaticDataEnd));
    }
}
