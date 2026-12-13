// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;

public sealed class RuntimeHelpersCompatibilityCompilationTests
{
    [Theory]
    [InlineData(false, WasmTarget.Wasm32)]
    [InlineData(false, WasmTarget.Wasm64)]
    [InlineData(true, WasmTarget.Wasm32)]
    [InlineData(true, WasmTarget.Wasm64)]
    public void CompilerExecutesRuntimeHelperCompatibilityContracts(
        bool optimize,
        WasmTarget target)
    {
        using var assets = TestAssets.Create();
        ICompilationScenarioExecutor executor = new CompilationScenarioExecutor(assets);

        var result = executor.Execute(new CompilationScenario(
            "RuntimeHelpersCompatibilityFixture",
            Source,
            "RuntimeHelpersCompatibilityFixture.EntryPoint",
            optimize,
            target,
            1,
            []));

        Assert.Equal(1, result);
    }

    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;

        namespace RuntimeHelpersCompatibilityFixture;

        public static class EntryPoint
        {
            private static int state;
            private static int depth;

            private static void Recurse()
            {
                RuntimeHelpers.EnsureSufficientExecutionStack();
                depth++;
                Recurse();
            }

            private static void RunCode(object? userData)
            {
                if ((int)userData! == 0) throw new InvalidOperationException();
            }

            private static void CleanupCode(object? userData, bool exceptionThrown)
            {
                state = exceptionThrown ? 2 : 1;
            }

            public static int Run(int input)
            {
                state = 0;
                RuntimeHelpers.PrepareConstrainedRegions();
                RuntimeHelpers.PrepareConstrainedRegionsNoOP();
                RuntimeHelpers.PrepareContractedDelegate(RunCode);
                RuntimeHelpers.ProbeForSufficientStack();
                RuntimeHelpers.EnsureSufficientExecutionStack();
                if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) return -4;
                // The host answers for the engine's stack, which Wasm code can't read: recursion that checks it at
                // every level is refused while the stack still has room, so the exception can be caught.
                depth = 0;
                try
                {
                    Recurse();
                    return -5;
                }
                catch (InsufficientExecutionStackException)
                {
                    if (depth < 1000) return -6;
                }
                if (!RuntimeHelpers.TryEnsureSufficientExecutionStack()) return -7;
                if (!RuntimeHelpers.Equals(RuntimeHelpers.GetObjectValue(input), input)) return -3;
                try
                {
                    RuntimeHelpers.ExecuteCodeWithGuaranteedCleanup(
                        RunCode,
                        CleanupCode,
                        input);
                    return state;
                }
                catch
                {
                    return -state;
                }
            }
        }
        """;
}
