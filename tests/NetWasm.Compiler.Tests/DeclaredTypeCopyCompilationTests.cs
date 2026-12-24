// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using Microsoft.Extensions.DependencyInjection;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.Core;
using NetWasm.TestInfrastructure;

namespace NetWasm.Compiler.Tests;

// What a program keeps of LINQ's ToArray, which copies a collection in one step and gathers any other source piece by
// piece: a program that passes only collections keeps no gathering code, whatever the collections' types, and one that
// also passes an iterator keeps it for that call.
public sealed class DeclaredTypeCopyCompilationTests
{
    private const string Gathering = "SegmentedArrayBuilder";

    [Theory]
    [InlineData(FinalWasmOptimization.O1, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.O3, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm32)]
    [InlineData(FinalWasmOptimization.Oz, WasmTarget.Wasm64)]
    public void OnlyASourceThatMayBeNoCollectionBringsTheGatheringCode(FinalWasmOptimization optimization, WasmTarget target)
    {
        using var assets = TestAssets.Create();
        var collections = Compile(assets, "Collections", "", optimization, target);
        var iterator = Compile(assets, "Iterator", " + Some(input).ToArray().Length", optimization, target);

        Assert.DoesNotContain(Gathering, Functions(assets, collections), StringComparison.Ordinal);
        Assert.Contains(Gathering, Functions(assets, iterator), StringComparison.Ordinal);
        Assert.Equal(12, CompilerTestSupport.ExecuteWithStandardWasiNode(
            collections.ApplicationModule, assets.Directory, 3, target, collections.StaticDataEnd));
    }

    // A set and a dictionary's keys answer ToArray's type tests alike, so both reach one copy of it. Inlining is off, as it
    // would take the copy's body into its callers.
    [Fact]
    public void SourcesWithTheSameAnswersShareACopy()
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, "Shared", "", FinalWasmOptimization.O1, WasmTarget.Wasm32, new(ManagedMethodInlining: ManagedMethodInlining.Disabled));

        Assert.Single(Bodies(result), static method => method.Definition.Name == "ToArray" &&
            method.DeclaringType.FullName == "System.Linq.Enumerable" &&
            method.KnownArguments?.Arguments is [{ Index: 0, Value: KnownTypeAnswers }]);
    }

    // The levels that make no copies compile the program as it is written.
    [Theory]
    [InlineData(FinalWasmOptimization.None)]
    [InlineData(FinalWasmOptimization.O0)]
    public void TheLevelsWithoutCopiesKeepTheMethod(FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var result = Compile(assets, "Collections", "", optimization, WasmTarget.Wasm32);

        Assert.DoesNotContain(Bodies(result), static method => method.KnownArguments is not null);
        Assert.Contains(Gathering, Functions(assets, result), StringComparison.Ordinal);
    }

    private static CompilationResult Compile(
        TestAssets assets, string name, string more, FinalWasmOptimization optimization, WasmTarget target,
        WasmOptimizationOverrides? overrides = null)
    {
        var assembly = assets.CompileOptimizedSource("DeclaredTypes" + name, $$"""
            using System.Collections.Generic;
            using System.Linq;

            public static class EntryPoint
            {
                private static IEnumerable<int> Some(int count)
                {
                    for (var index = 0; index < count; index++) yield return index;
                }

                public static int Run(int input)
                {
                    var set = new HashSet<int> { input, input + 1 };
                    var map = new Dictionary<int, int> { [input] = 1, [5] = 2 };
                    return set.ToArray()[1] + map.Keys.ToArray()[0] + map.Keys.ToArray()[1]{{more}};
                }
            }
            """);
        return NetWasmCompiler.Compile(new CompilerOptions(assembly, [.. TestAssets.WithFrameworkReferences(assembly, [assets.CoreLib])],
            "EntryPoint", "Run", [], Target: target, Optimization: optimization, OptimizationOverrides: overrides));
    }

    private static IEnumerable<MethodInstanceModel> Bodies(CompilationResult result) =>
        result.Program.Methods.Values.Concat(result.Program.ConstructedMethods.Values).Select(static body => body.Method);

    // The module's function names, as wasm-tools prints them.
    private static string Functions(TestAssets assets, CompilationResult result)
    {
        var module = Path.Combine(assets.Directory, "functions.wasm");
        File.WriteAllBytes(module, result.ApplicationModule);
        using var services = new ServiceCollection().AddNetWasmCompiler().BuildServiceProvider();
        var printed = services.GetRequiredService<IWasmTools>().Run("print", module);
        Assert.True(printed.ExitCode == 0, printed.StandardError);
        return string.Join('\n', printed.StandardOutput.Split('\n').Where(static line => line.StartsWith("  (func ", StringComparison.Ordinal)));
    }
}
