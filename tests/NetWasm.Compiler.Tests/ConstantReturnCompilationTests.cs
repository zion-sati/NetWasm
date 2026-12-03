// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// A method that is not inlined but returns null on every path still runs (its argument check throws as on desktop),
// and its caller knows the null: what only a found value reaches is not compiled where constant call folding runs (O2,
// O3, Os, Oz). O0 keeps the call's result, and every level returns desktop's values.
public sealed class ConstantReturnCompilationTests
{
    private const string Source = """
        using System;
        using System.Runtime.CompilerServices;
        namespace ConstantReturn;
        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static string? Find(int key)
            {
                if (key < -1000) throw new ArgumentOutOfRangeException(nameof(key));
                return null;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            public static int OnlyAFoundValueReachesThis(string found) => found.Length;

            public static int Run(int input)
            {
                try
                {
                    var found = Find(input);
                    return found is null ? input : OnlyAFoundValueReachesThis(found);
                }
                catch (ArgumentOutOfRangeException)
                {
                    return -1;
                }
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.Oz, true)]
    [InlineData(FinalWasmOptimization.O3, true)]
    [InlineData(FinalWasmOptimization.O0, false)]
    public void ACallReturningNullOnEveryPathDecidesItsCaller(FinalWasmOptimization optimization, bool folds)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource("ConstantReturn", Source);

        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "ConstantReturn.EntryPoint", "Run",
            [new("run", "ConstantReturn.EntryPoint", "Run")], Optimization: optimization,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));

        Assert.Equal(!folds, result.Program.Methods.Values.Any(static body => body.Method.Definition.Name == "OnlyAFoundValueReachesThis"));
        Assert.Equal(5, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 5, WasmTarget.Wasm32,
            result.StaticDataEnd));
        Assert.Equal(-1, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, -2000, WasmTarget.Wasm32,
            result.StaticDataEnd));
    }
}
