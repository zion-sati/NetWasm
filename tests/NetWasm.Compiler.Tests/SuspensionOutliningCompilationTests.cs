// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

using static CompilerTestSupport;
using static InliningHints;

// Outside a loop, what an await does when it cannot complete at once is a function of its own, so a method whose await
// completes keeps no registers and no frame room for it. The program computes as desktop .NET does whether the task is
// complete or not.
public sealed class SuspensionOutliningCompilationTests
{
    [Theory]
    [InlineData(FinalWasmOptimization.O3)]
    [InlineData(FinalWasmOptimization.Oz)]
    public void AnAwaitsSuspensionIsAFunctionOfItsOwn(FinalWasmOptimization preset)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSourceWithCompiler("OutlinedSuspension", """
            using System.Runtime.CompilerServices;
            using System.Threading.Tasks;
            public static class EntryPoint
            {
                private static readonly TaskCompletionSource<int> s_later = new();
                [MethodImpl(MethodImplOptions.NoInlining)]
                private static async Task<int> Once(Task<int> task) => await task + 1;
                public static int Run(int input)
                {
                    var now = Once(Task.FromResult(input));
                    var later = Once(s_later.Task);
                    var waited = later.IsCompleted ? 0 : 100;
                    s_later.SetResult(input * 2);
                    return now.GetAwaiter().GetResult() + later.GetAwaiter().GetResult() + waited;
                }
            }
            """, TestAssets.RepositorySdkVersion, "latest", optimize: true, features: ["runtime-async=on"]);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [],
            Optimization: preset));

        Assert.Contains(FunctionNames(result.ApplicationModule), static name =>
            name.StartsWith("EntryPoint::Once", StringComparison.Ordinal) && name.Contains(".outlined.", StringComparison.Ordinal));
        Assert.Equal(117, ExecuteWithStandardWasiNode(
            result.ApplicationModule, assets.Directory, 5, WasmTarget.Wasm32, result.StaticDataEnd));
    }
}
