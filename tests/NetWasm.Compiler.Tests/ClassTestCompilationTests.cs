// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.Extensions.DependencyInjection;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// A list read as an IEnumerable<int>. Where every list the program makes runs List's own GetEnumerator, the call is that method's
// and needs no test of the list's class. Where a list with an enumerator of its own arrives too, the test comes, and the call stays
// for that list. A patch of a hot reload build may bring such a list, so there the call stays alone, whatever arrives.
public sealed class ClassTestCompilationTests
{
    [Theory]
    [InlineData(false, false, FinalWasmOptimization.O3, 0, 0)]
    [InlineData(true, false, FinalWasmOptimization.O3, 1, 1)]
    [InlineData(false, false, FinalWasmOptimization.Oz, 0, 0)]
    [InlineData(true, false, FinalWasmOptimization.Oz, 1, 1)]
    [InlineData(false, true, FinalWasmOptimization.O0, 0, 1)]
    [InlineData(true, true, FinalWasmOptimization.O0, 0, 1)]
    public void ACallIsTestedOnlyWhereAnotherClassArrives(
        bool isExtended, bool isHotReload, FinalWasmOptimization optimization, int tests, int calls) =>
        Assert.Equal((tests, calls), Sum(isExtended, isHotReload, optimization));

    [Fact]
    public void WithoutTheTestsTheCallStays() => Assert.Equal((0, 1), Sum(isExtended: true, isHotReload: false, FinalWasmOptimization.O3, static services =>
        services.AddSingleton<IWasmOptimizationSettingsResolver>(new Untested(new WasmOptimizationSettingsResolver(new ManagedOptimizationModeResolver())))));

    // How many class tests and calls for an enumerator the method that loops over the list has.
    private static (int Tests, int Calls) Sum(
        bool isExtended, bool isHotReload, FinalWasmOptimization optimization, Action<IServiceCollection>? configure = null)
    {
        const string source = """
            using System.Collections.Generic;
            using System.Runtime.CompilerServices;

            public sealed class Reversed : List<int>, IEnumerable<int>
            {
                IEnumerator<int> IEnumerable<int>.GetEnumerator()
                {
                    for (var index = Count - 1; index >= 0; index--) yield return this[index];
                }
            }

            public static class EntryPoint
            {
                public static int Run(int value)
                {
                    List<int>[] lists =
                    [
                        new List<int> { value, 2, 3 },
            #if EXTENDED
                        new Reversed { value, 5 },
            #endif
                    ];
                    var sum = 0;
                    foreach (var list in lists) sum += Sum(list);
                    return sum;
                }

                [MethodImpl(MethodImplOptions.NoInlining)]
                private static int Sum(List<int> list)
                {
                    IEnumerable<int> read = list;
                    var sum = 0;
                    foreach (var item in read)
                    {
                        if ((item & 1) != 0) sum += item;
                    }
                    return sum;
                }
            }
            """;
        using var assets = TestAssets.Create();
        var assembly = assets.CompileOptimizedSource("ClassTests", isExtended ? "#define EXTENDED\n" + source : source);
        var services = new ServiceCollection().AddNetWasmCompiler();
        configure?.Invoke(services);
        using var provider = services.BuildServiceProvider();
        var compilation = NetWasmCompiler.Compile(provider, new CompilerOptions(
            assembly, isHotReload ? [assets.CoreLib] : [.. assets.Framework], "EntryPoint", "Run", [], Target: WasmTarget.Wasm32,
            Optimization: optimization)
        {
            HotReloadAssemblies = isHotReload ? ["ClassTests"] : [],
        });

        var code = Assert.Single(compilation.Program.Methods.Values, static method => method.Method.Definition.Name == "Sum").Body.Instructions;
        return (code.Count(static instruction => instruction.Operation == CilOperation.MaterializeType),
            code.Count(static instruction =>
                instruction is { Operation: CilOperation.CallVirtual, Operand: CilOperand.MethodInstance { Value.Definition.Name: "GetEnumerator" } }));
    }

    private sealed class Untested(IWasmOptimizationSettingsResolver settings) : IWasmOptimizationSettingsResolver
    {
        public WasmOptimizationSettings Resolve(FinalWasmOptimization preset, WasmOptimizationOverrides? options = null) =>
            settings.Resolve(preset, options) with { MadeObjectClassTests = MadeObjectClassTestPolicy.Disabled };
    }
}
