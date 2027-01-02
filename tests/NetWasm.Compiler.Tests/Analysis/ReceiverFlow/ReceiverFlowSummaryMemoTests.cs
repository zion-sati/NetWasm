// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Reflection;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.ReceiverFlow;
using NetWasm.Compiler.ComponentModel.Optimization;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Layout;
using NetWasm.Compiler.Metadata;
using static NetWasm.Compiler.Tests.Analysis.Constants.ConstantArgumentProgramReducerTests;

namespace NetWasm.Compiler.Tests.Analysis.ReceiverFlow;

// A restart's flow takes the summaries the flow it replaces made: a summary holds while the body is the one it was made
// from, its comparisons guard the same groups and each call it asked about is still a dispatch site or still not one.
public sealed class ReceiverFlowSummaryMemoTests
{
    private static readonly CliTypeIdentity Made = CliTypeIdentity.Named(new("Test"), "Test", "Made", false);

    [Fact]
    public void ASummaryHoldsOnlyForTheSameBodyGuardsAndAnswers()
    {
        var body = Managed();
        var summary = Summary();
        Func<string, bool> asBefore = static key => key == "M@4";
        ReceiverFlowSummaryMemo Seeded()
        {
            var memo = new ReceiverFlowSummaryMemo();
            Assert.Equal(new ReceiverFlowSummaryRecall(summary, Made: true), memo.Recall(
                new(body, new Dictionary<int, int> { [4] = 0 }), asBefore, () => new(summary, [("M@4", true), ("M@9", false)])));
            return memo;
        }

        Assert.Equal(new ReceiverFlowSummaryRecall(summary, Made: false),
            Seeded().Recall(new(body, new Dictionary<int, int> { [4] = 0 }), asBefore, Unexpected));
        Assert.True(Remade(Seeded(), body, new Dictionary<int, int> { [4] = 0 }, static _ => true));
        Assert.True(Remade(Seeded(), body, new Dictionary<int, int> { [4] = 0 }, static _ => false));
        Assert.True(Remade(Seeded(), body, null, asBefore));
        Assert.True(Remade(Seeded(), body, new Dictionary<int, int> { [4] = 1 }, asBefore));
        Assert.True(Remade(Seeded(), body, new Dictionary<int, int> { [5] = 0 }, asBefore));
        Assert.True(Remade(Seeded(), Rewritten(body), new Dictionary<int, int> { [4] = 0 }, asBefore));
        Assert.True(Remade(new ReceiverFlowSummaryMemo(), body, new Dictionary<int, int> { [4] = 0 }, asBefore));
        var unguarded = new ReceiverFlowSummaryMemo();
        unguarded.Recall(new(body, null), asBefore, () => new(summary, []));
        Assert.True(Remade(unguarded, body, new Dictionary<int, int> { [4] = 0 }, asBefore));
    }

    // With the compile's VerifyRoundReuse, a summary the memo gives back is checked against the body summarized again.
    [Fact]
    public void AVerifyingMemoFailsWhereAFreshSummaryDiffers()
    {
        var memo = new ReceiverFlowSummaryMemo(verifies: true);
        var body = Managed();
        var summary = Summary();
        memo.Recall(new(body, null), static _ => false, () => new(summary, []));

        Assert.Same(summary, memo.Recall(new(body, null), static _ => false, static () => new(Summary(), [])).Summary);
        var error = Assert.Throws<InvalidOperationException>(() =>
            memo.Recall(new(body, null), static _ => false, static () => new(Summary() with { Allocated = [Made] }, [])));
        Assert.Contains(body.Method.CanonicalName, error.Message, StringComparison.Ordinal);
    }

    // A finished program's flow is the last: it makes each summary.
    [Fact]
    public void WithoutAMemoEverySummaryIsMade()
    {
        var summary = Summary();
        Assert.Equal(new ReceiverFlowSummaryRecall(summary, Made: true),
            NoReceiverFlowSummaryMemo.Instance.Recall(new(Managed(), null), static _ => false, () => new(summary, [])));
        Assert.Throws<ArgumentNullException>(() =>
            NoReceiverFlowSummaryMemo.Instance.Recall(new(Managed(), null), static _ => false, null!));
    }

    // The observer is told each summary once: a restart's flow tells it only those it makes. A replay summarizes nothing
    // and lets the summaries go, so a restart after it summarizes every body again.
    [Fact]
    public void ARestartsFlowSummarizesOnlyTheBodiesTheFlowItReplacesDidNotHave()
    {
        var observer = new CountingObserver();
        var restart = new ReceiverFlowRestart();
        var factory = new ClosureReceiverFlowFactory(Services(), ReceiverFlowDispatchPolicy.EveryVirtualCall,
            failOnUnreachedBodies: false, observer, SharedReceiverExpansions.Create(verifies: false), new RenamedCalls(), restart);
        var body = Managed();

        Finish(factory.Create(Ledger(body), null, [], ReachabilityRoots.Empty));
        Assert.Equal(1, observer.Count);

        restart.Requested = true;
        Finish(factory.Create(Ledger(body), null, [], ReachabilityRoots.Empty));
        Assert.Equal(1, observer.Count);

        restart.Requested = true;
        Finish(factory.Create(Ledger(Rewritten(body)), null, [], ReachabilityRoots.Empty));
        Assert.Equal(2, observer.Count);

        Finish(factory.Create(Ledger(body), null, [], ReachabilityRoots.Empty));
        restart.Requested = true;
        Finish(factory.Create(Ledger(body), null, [], ReachabilityRoots.Empty));
        Assert.Equal(3, observer.Count);
    }

    // A flow that runs again sees the calls as they are named by then; the builds that replay it look for no older name.
    [Fact]
    public void ARestartForgetsTheCallsRenamedBeforeIt()
    {
        var restart = new ReceiverFlowRestart();
        var renames = new RenamedCalls();
        var factory = new ClosureReceiverFlowFactory(Services(), ReceiverFlowDispatchPolicy.EveryVirtualCall,
            failOnUnreachedBodies: false, new CountingObserver(), SharedReceiverExpansions.Create(verifies: false), renames, restart);
        var body = Managed();
        Finish(factory.Create(Ledger(body), null, [], ReachabilityRoots.Empty));
        Assert.False(restart.Replays);
        renames.Record("Caller", 4, new RenamedCall("Caller@4", "Declared", "Sealed"));

        Assert.Throws<InvalidOperationException>(() => factory.Create(Ledger(body), null, [], ReachabilityRoots.Empty));
        restart.Requested = true;
        Finish(factory.Create(Ledger(body), null, [], ReachabilityRoots.Empty));

        Assert.Empty(renames.All);
        Assert.Null(renames.Of("Caller"));
        Assert.False(restart.Replays);
        Finish(factory.Create(Ledger(body), null, [], ReachabilityRoots.Empty));
        Assert.True(restart.Replays);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var memo = new ReceiverFlowSummaryMemo();
        var body = Managed();
        Assert.Throws<ArgumentNullException>(() => memo.Recall(new(body, null), null!, Unexpected));
        Assert.Throws<ArgumentNullException>(() => memo.Recall(new(body, null), static _ => false, null!));
    }

    private static bool Remade(ReceiverFlowSummaryMemo memo, ManagedMethodBody body, IReadOnlyDictionary<int, int>? guarded,
        Func<string, bool> isDispatchSite) => memo.Recall(new(body, guarded), isDispatchSite, static () => new(Summary(), [])).Made;

    private static ReceiverFlowSummary Summary() => new([], [], [], [], []);

    private static MadeReceiverFlowSummary Unexpected() => throw new InvalidOperationException("summarized again");

    // The same method's body as a reduction gives it back: the same code, read again.
    private static ManagedMethodBody Rewritten(ManagedMethodBody body) => new(body.Method, body.ControlFlow with { });

    private static ReachabilityLedger Ledger(ManagedMethodBody body)
    {
        var ledger = new ReachabilityLedger();
        ledger.AddBody(body.Method, body);
        return ledger;
    }

    private static void Finish(ClosureReceiverFlow flow)
    {
        flow.Settle();
        flow.SiteAdmissions();
    }

    private sealed class CountingObserver : IReceiverFlowSummaryObserver
    {
        public int Count { get; private set; }

        public void Summarized(ManagedMethodBody body, ReceiverFlowSummary summary) => Count++;
    }

    private static ReceiverFlowServices Services() => new(
        new ReceiverFlowBatchSummarizerFactory(new ReceiverFlowSummarizerFactory(Unused<ICalledMethodResolver>(),
            Unused<ITypeOperandResolver>(), Unused<IFieldRepository>(), Unused<IDelegateTypeRecognizer>(), Unused<IDispatchSiteKeyBuilder>(), Unused<IRuntimeWrittenFields>(),
            Unused<IReflectionObjectBounds>(), Unused<ITypeIdentityResolver>(), Unused<IReceiverFlowInlineArrays>(), Unused<IPlacedReferenceReader>())),
        Unused<IAddressCallClassifier>(), Unused<IDelegateTypeRecognizer>(), Unused<ITypeRelationshipClassifier>(),
        Unused<ITypeRelationshipKeyResolver>(), new NoIntrinsics(), new TypeNumbering(), Unused<IRetypedReferenceClassifier>(), Unused<IReceiverFlowFieldLayouts>(),
        Unused<IReceiverFlowBaseTypes>(), new ReceiverFlowArgumentTypeReader(new ArgumentTypeReader()));

    private sealed class NoIntrinsics : IRuntimeIntrinsicRegistry
    {
        public bool TryGetIntrinsic(EntityKey method, out RuntimeIntrinsic intrinsic)
        {
            intrinsic = default;
            return false;
        }
    }

    // A collaborator these bodies never need.
    private static T Unused<T>() where T : class => DispatchProxy.Create<T, UnexpectedCall>();

    public class UnexpectedCall : DispatchProxy
    {
        protected override object? Invoke(MethodInfo? targetMethod, object?[]? args) =>
            throw new InvalidOperationException($"the flow called {targetMethod?.Name}");
    }
}
