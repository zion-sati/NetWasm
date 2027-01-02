// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.GarbageCollection.Tests.ByRefEffects;

namespace NetWasm.Compiler.GarbageCollection.Tests;

using static ByRefFixtures;

// The program's analysis and one method's read the same effects from a body.
public sealed class ManagedByRefAnalysisFactoryTests
{
    // Clears the pair its argument addresses.
    private static readonly ManagedMethodBody Clear = Body(new Methods(), Method(1, Void, PairAddress),
        I(0, CilOperation.LoadArgument, Index(0)),
        I(1, CilOperation.InitializeObject, new CilOperand.TypeIdentity(Pair)),
        I(2, CilOperation.Return));

    [Fact]
    public void TheProgramsAnalysisFindsAMethodsWrites()
    {
        var effects = ManagedByRefAnalysisFactory.CreateAnalyzer(new Methods(), new NoIntrinsics(), new NoReplaceableMethods(), new IndexedWorkExecutor(LargeStackWorkRunnerFactory.Shared), 1).Analyze(new(
            ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty,
            ImmutableDictionary<string, ManagedMethodBody>.Empty.Add("Clear", Clear),
            ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        AssertEffects(effects.Methods["Clear"], [0], [], []);
    }

    [Fact]
    public void OneMethodsSummaryFindsThemToo()
    {
        var summary = ManagedByRefAnalysisFactory.CreateSummarizer(new Methods(), new NoIntrinsics(), new NoReplaceableMethods()).Summarize(new(
            "Clear", Clear, new HashSet<string> { "Clear" }, ImmutableDictionary<EntityKey, string>.Empty,
            ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty, ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        AssertEffects(summary.Effects, [0], [], []);
        Assert.Empty(summary.Callees);
    }

    // Its next body may do anything with any argument, so its callers and an edit of it both find the same.
    [Fact]
    public void AMethodAPatchMayReplaceDoesAllWithEachArgument()
    {
        var replaceable = new AssemblyMethodClassifier(new HashSet<string> { Clear.Method.Definition.Key.Assembly.Name });
        var effects = ManagedByRefAnalysisFactory.CreateAnalyzer(new Methods(), new NoIntrinsics(), replaceable,
            new IndexedWorkExecutor(LargeStackWorkRunnerFactory.Shared), 1).Analyze(new(
            ImmutableDictionary<EntityKey, ManagedMethodBody>.Empty,
            ImmutableDictionary<string, ManagedMethodBody>.Empty.Add("Clear", Clear),
            ImmutableDictionary<string, DispatchCallSiteModel>.Empty));
        var summary = ManagedByRefAnalysisFactory.CreateSummarizer(new Methods(), new NoIntrinsics(), replaceable).Summarize(new(
            "Clear", Clear, new HashSet<string> { "Clear" }, ImmutableDictionary<EntityKey, string>.Empty,
            ImmutableDictionary<string, ManagedByRefMethodEffects>.Empty, ImmutableDictionary<string, DispatchCallSiteModel>.Empty));

        AssertEffects(effects.Methods["Clear"], [0], [0], [0]);
        AssertEffects(summary.Effects, [0], [0], [0]);
        Assert.Empty(summary.Callees);
    }

    private sealed class NoIntrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }
}
