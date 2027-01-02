// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A dictionary's TryGetValue called with the address of a local is inlined at O3, and what it calls checks the dictionary for
// null in its place: no address of the local is left, so it needs no memory. At Oz the call stays.
public sealed class OutArgumentCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;
        using System.Runtime.CompilerServices;

        public static class EntryPoint
        {
            [MethodImpl(MethodImplOptions.NoInlining)]
            private static int Look(Dictionary<int, int> map, int count)
            {
                var sum = 0;
                for (var key = 0; key < count; key++) if (map.TryGetValue(key, out var value)) sum += value;
                return sum;
            }

            public static int Run(int input)
            {
                var map = new Dictionary<int, int> { [1] = 10, [4] = 40, [input + 90] = 7 };
                try
                {
                    return Look(map, 100) + Look(null!, 1);
                }
                catch (NullReferenceException)
                {
                    return 1000 + Look(map, 100);
                }
            }
        }
        """;

    [Theory]
    [InlineData(FinalWasmOptimization.O3, "CallVirtual FindValue", false)]
    [InlineData(FinalWasmOptimization.Oz, "CallVirtual TryGetValue", true)]
    public void ATryMethodIsInlinedWhereItAnswersInALocal(FinalWasmOptimization optimization, string call, bool addressed)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("OutArguments", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(assembly, [assets.CoreLib], "EntryPoint", "Run", [], Optimization: optimization));

        var look = Assert.Single(result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values)
            .Where(static method => method.Method.Definition is { LoopTwinOf: null, Name: "Look" })
            .DistinctBy(static method => method.Method.CanonicalName));
        var code = look.ControlFlow.Graph.MethodBody.Instructions;
        Assert.Contains(call, code
            .Where(static instruction => instruction.Operation is CilOperation.Call or CilOperation.CallVirtual)
            .Select(static instruction => $"{instruction.Operation} {((CilOperand.MethodInstance)instruction.Operand).Value.Definition.Name}"));
        Assert.Equal(addressed, code.Any(static instruction => instruction.Operation == CilOperation.LoadLocalAddress));
        Assert.Equal(1057, CompilerTestSupport.ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 0, WasmTarget.Wasm32, result.StaticDataEnd));
    }
}
