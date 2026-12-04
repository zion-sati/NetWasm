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

    // RuntimeAsync.ContextsMayChange returns true as written, and the compiler answers it later from the whole program
    // (ContextChangeFactProgramReducer). Read as a constant return, the as-written true reached every direct await
    // first, and each await then went through its callee's request and entry: completed awaits ran up to six times
    // slower and an exception through ten frames four times. The query is no constant return, so with no ambient context
    // ever changed each await calls its callee's separate body, never its entry, at every level that folds the query.
    private const string AwaitSource = """
        using System;
        using System.Runtime.CompilerServices;
        using System.Threading.Tasks;
        namespace FactQueries;
        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async ValueTask<int> Inner(int value)
            {
                await default(ValueTask);
                if (value < 0) throw new InvalidOperationException();
                return value * 3 + 1;
            }

            [MethodImpl(MethodImplOptions.NoInlining)]
            private static async Task<int> Middle(int value) => await Inner(value) + 1;

            private static async Task<int> Outer(int value)
            {
                try
                {
                    return await Middle(value);
                }
                catch (InvalidOperationException)
                {
                    return -1;
                }
            }

            public static int Run(int input) => Outer(input).GetAwaiter().GetResult();
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.Oz)]
    [InlineData(FinalWasmOptimization.O3)]
    public void AFactQueryIsNoConstantReturn(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSourceWithCompiler("FactQueries", AwaitSource, TestAssets.RepositorySdkVersion, "latest",
            optimize: true, features: ["runtime-async=on"]);

        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "FactQueries.EntryPoint", "Run",
            [new("run", "FactQueries.EntryPoint", "Run")], Optimization: optimization,
            WitPath: Path.Combine(assets.Root, "wit", "netwasm-platform-1.0.0"),
            WitWorld: "netwasm:platform/platform@1.0.0"));

        // Middle awaits Inner and Outer awaits Middle: each await calls the callee's separate body, never its entry (a
        // body loads its own entry's address, which is no call).
        var awaits = result.Program.Methods.Values
            .Where(static body => body.Method.Definition.Name is "Middle" or "Outer")
            .SelectMany(static body => body.Body.Instructions)
            .Where(static instruction => instruction.Operation is CilOperation.Call or CilOperation.CallVirtual)
            .Select(static instruction => instruction.Operand)
            .OfType<CilOperand.MethodInstance>()
            .Select(static operand => operand.Value.Definition)
            .Where(static method => method.Name is "Inner" or "Middle")
            .ToArray();
        Assert.Contains(awaits, static method => method.RuntimeAsyncBodyOf is not null);
        Assert.DoesNotContain(awaits, static method => method.RuntimeAsyncBodyOf is null);
        Assert.Equal(17, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 5, WasmTarget.Wasm32,
            result.StaticDataEnd));
        Assert.Equal(-1, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, -5, WasmTarget.Wasm32,
            result.StaticDataEnd));
    }
}
