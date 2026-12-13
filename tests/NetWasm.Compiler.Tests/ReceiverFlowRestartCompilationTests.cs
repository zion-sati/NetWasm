// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Constants;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ComponentModel;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Metadata;
using NetWasm.TestInfrastructure;
using static NetWasm.Compiler.Tests.CompilerTestSupport;

namespace NetWasm.Compiler.Tests;

// The builds after the first closure build replay its receiver flow, which holds while a reduction only simplifies
// bodies. An attribute query on a run-time Type builds its attributes after the first build: a method one of them
// reaches passes a Key into Dictionary<object, int>, whose comparer the first build had settled with the string keys
// Main passes. Replayed, the comparer's GetHashCode call admitted strings only and the Key failed its dispatch
// (InvalidCastException) at O1 and above; the query's change now runs the flow again. Desktop .NET 11 returns 11.
public sealed class ReceiverFlowRestartCompilationTests
{
    private const string Source = """
        using System;
        using System.Collections.Generic;

        namespace FlowRestart;

        [AttributeUsage(AttributeTargets.Class)]
        public class CountingAttribute : Attribute
        {
            public virtual int Count()
            {
                var keyed = new Dictionary<object, int>();
                keyed[new Key()] = 1;
                keyed[new Key()] = 2;
                return keyed.Count;
            }
        }

        public sealed class Key
        {
            public override int GetHashCode() => 7;
            public override bool Equals(object? other) => other is Key;
        }

        [Counting] public class Marked { }

        public class Plain { }

        public static class EntryPoint
        {
            private static Type Pick(int input) => input > 0 ? typeof(Marked) : typeof(Plain);

            public static int Run(int input)
            {
                var early = new Dictionary<object, int>();
                early["first"] = 1;
                try
                {
                    var counting = (CountingAttribute?)Attribute.GetCustomAttribute(Pick(input), typeof(CountingAttribute));
                    return early.Count * 10 + (counting?.Count() ?? 5);
                }
                catch (InvalidCastException)
                {
                    return -1;
                }
            }
        }
        """;

    public static TheoryData<WasmTarget, FinalWasmOptimization> Cases() => new()
    {
        { WasmTarget.Wasm32, FinalWasmOptimization.O0 },
        { WasmTarget.Wasm32, FinalWasmOptimization.O1 },
        { WasmTarget.Wasm32, FinalWasmOptimization.Oz },
        { WasmTarget.Wasm64, FinalWasmOptimization.O3 },
    };

    [Theory]
    [MemberData(nameof(Cases))]
    public void ObjectsAQueryBuildsAfterTheFirstBuildReachSettledCallees(WasmTarget target, FinalWasmOptimization optimization)
    {
        using var assets = TestAssets.Create();
        var assembly = assets.CompileSource($"ReceiverFlowRestart{target}{optimization}", Source);
        var result = NetWasmCompiler.Compile(new CompilerOptions(
            assembly, [assets.CoreLib], "FlowRestart.EntryPoint", "Run", [], Target: target, Optimization: optimization));
        Assert.Equal(11, ExecuteWithStandardWasiNode(result.ApplicationModule, assets.Directory, 1, target,
            result.StaticDataEnd));
    }

    [Fact]
    public void ARestartIsTakenOnce()
    {
        var restart = new ReceiverFlowRestart();
        Assert.False(restart.Take());
        restart.Request();
        Assert.True(restart.Take());
        Assert.False(restart.Take());
    }

    [Fact]
    public void OnlyAReductionThatChangesTheProgramAsksForARestart()
    {
        var restart = new ReceiverFlowRestart();
        var unchanged = new ReceiverFlowRestartingReducer(new FixedReducer(new Dictionary<string, CilMethodBody>()), restart);
        Assert.Empty(unchanged.Reduce(EmptyProgram(), ReachabilityRoots.Empty));
        Assert.False(restart.Take());
        var body = new CilMethodBody(Run(), 0, [], []);
        var changing = new ReceiverFlowRestartingReducer(new FixedReducer(new Dictionary<string, CilMethodBody> { ["M"] = body }), restart);
        Assert.Same(body, changing.Reduce(EmptyProgram(), ReachabilityRoots.Empty)["M"]);
        Assert.True(restart.Take());
    }

    [Fact]
    public void ARestartingReducerNeedsAReducerAndARestart()
    {
        Assert.Throws<ArgumentNullException>(() => new ReceiverFlowRestartingReducer(null!, new ReceiverFlowRestart()));
        Assert.Throws<ArgumentNullException>(() => new ReceiverFlowRestartingReducer(new FixedReducer(new Dictionary<string, CilMethodBody>()), null!));
    }

    private static MethodDefinitionModel Run()
    {
        var assembly = new AssemblyIdentity("FlowRestartProgram");
        return new MethodDefinitionModel(new EntityKey(assembly, 2), new EntityKey(assembly, 1), "Run", true,
            MethodSignatureModel.Create(CliValueKind.Void), 0);
    }

    private static ReachableProgram EmptyProgram() => new(Run(), [], [], [], [], [], [], [], [], [], []);

    private sealed class FixedReducer(IDictionary<string, CilMethodBody> changes) : IReachableProgramReducer
    {
        public ImmutableDictionary<string, CilMethodBody> Reduce(ReachableProgram program, ReachabilityRoots roots) =>
            changes.ToImmutableDictionary(StringComparer.Ordinal);
    }
}
