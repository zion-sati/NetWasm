// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.TypeSwitches;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.TypeSwitches.TypeSwitchFoldTestSupport;

namespace NetWasm.Compiler.Tests.Analysis.TypeSwitches;

public sealed class TypeSwitchLedgerTests
{
    private static readonly CliTypeIdentity X = Named("X");
    private static readonly CliTypeIdentity Y = Named("Y");
    private static readonly CliTypeIdentity Z = Named("Z");

    [Fact]
    public void AGroupWaitsForItsTypeAndOpensOnceItIsSeen()
    {
        var ledger = new TypeSwitchLedger();
        var planner = new Planner();
        ledger.File(MethodAnalysis(Group(X)));

        Assert.True(ledger.HasWork(default));
        ledger.Plan(planner, default);
        Assert.False(ledger.HasWork(default));
        Assert.Empty(ledger.Opening);

        ledger.See(X);
        ledger.See(X);

        Assert.True(ledger.CanMake(X));
        Assert.Equal([X], ledger.Opening);
        Assert.True(ledger.HasWork(default));
    }

    [Fact]
    public void AGroupFiledForATypeAlreadySeenCanOpenAtOnce()
    {
        var ledger = new TypeSwitchLedger();
        ledger.See(X);

        ledger.File(MethodAnalysis(Group(X)));

        Assert.Equal([X], ledger.Opening);
    }

    [Fact]
    public void ABodyWithoutComparisonsFilesNothing()
    {
        var ledger = new TypeSwitchLedger();

        ledger.File(MethodAnalysis());

        Assert.Empty(ledger.Methods);
        Assert.False(ledger.HasWork(default));
    }

    [Fact]
    public void OnlyTheGroupsInNoOtherWaitAndEveryGroupsDispatchedCallsAreGuarded()
    {
        var ledger = new TypeSwitchLedger();
        var dispatch = new ReachabilityDispatch("Fixture.Owner::Resolve@12",
            new("Fixture.Owner::Resolve", 0x12, Method("Fixture.Owner", "Work", 3), CilOperation.CallVirtual));
        var analysis = MethodAnalysis(Group(X), Group(Y, parent: 0) with { Instructions = Facts() with { Dispatches = [dispatch] } });

        ledger.File(analysis);

        Assert.Equal([X], ledger.Waiting.Keys);
        Assert.Contains(dispatch.Key, ledger.GuardedDispatchSites);
        var method = ledger.Methods[analysis.Method.CanonicalName];
        Assert.Equal([[1], []], method.Children.Select(children => children.ToArray()));
        Assert.Equal([false, false], method.Open);

        ledger.File(method, 1);
        Assert.Equal([X, Y], ledger.Waiting.Keys);
    }

    [Fact]
    public void AScanOfTheTypeTableOpensEveryGroupByTypeName()
    {
        var ledger = new TypeSwitchLedger();
        ledger.File(MethodAnalysis(Group(Y)));
        ledger.File(MethodAnalysis(token: 2, Group(X)));

        ledger.Scan();
        ledger.Scan();
        ledger.File(MethodAnalysis(token: 3, Group(Z)));

        Assert.True(ledger.Scans);
        Assert.True(ledger.CanMake(Named("Unseen")));
        Assert.Equal([X, Y, Z], ledger.Opening);
    }

    [Fact]
    public void TheTypeFactsOfTheSeenTypesArePlannedOnceUnderEachReads()
    {
        var ledger = new TypeSwitchLedger();
        var planner = new Planner { Planned = { [X] = [Y] } };
        ledger.See(X);
        // Nothing waits yet: nothing is planned.
        ledger.Plan(planner, default);
        Assert.Empty(planner.Seeds);

        ledger.File(MethodAnalysis(Group(Y)));
        ledger.Plan(planner, default);
        ledger.Plan(planner, default);

        Assert.Equal([[X]], planner.Seeds);
        Assert.True(ledger.CanMake(Y));
        Assert.Equal([Y], ledger.Opening);

        // Reads that grew plan every seed again under them.
        var reads = new RuntimeTypeFactReads(ElementTypes: true);
        Assert.True(ledger.HasWork(reads));
        ledger.See(Z);
        ledger.Plan(planner, reads);
        Assert.Equal([[X], [X, Z]], planner.Seeds);
        Assert.Throws<ArgumentNullException>(() => ledger.Plan(null!, reads));
    }

    [Fact]
    public void AGroupOpensOnceAndIsRecordedInOrder()
    {
        var ledger = new TypeSwitchLedger();
        var analysis = MethodAnalysis(Group(X), Group(Y));
        ledger.File(analysis);
        var method = ledger.Methods[analysis.Method.CanonicalName];

        ledger.Open(method, 1);
        ledger.Open(method, 0);

        Assert.Equal([true, true], method.Open);
        Assert.Equal([(analysis.Method.CanonicalName, 1), (analysis.Method.CanonicalName, 0)], ledger.Opened);
        var failure = Assert.Throws<InvalidOperationException>(() => ledger.Open(method, 1));
        Assert.Contains("(group 1) opened twice", failure.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void TheOpeningsTakeTheGroupsOfEachTypeThatBecameSeenInOrder()
    {
        var ledger = new TypeSwitchLedger();
        var planner = new Planner { Planned = { [X] = [Z] } };
        var openings = new TypeSwitchOpenings(planner);
        var first = MethodAnalysis(Group(Z), Group(Y));
        var second = MethodAnalysis(token: 2, Group(Z));
        ledger.File(first);
        ledger.File(second);

        Assert.Empty(openings.Take(ledger, default));
        ledger.See(Y);
        ledger.See(X);
        var ready = openings.Take(ledger, default);

        // Y was seen first; Z became seen when X's type facts were planned. Each type's groups come in filing order.
        Assert.Equal([(first.Method.CanonicalName, 1), (first.Method.CanonicalName, 0), (second.Method.CanonicalName, 0)],
            ready.Select(entry => (entry.Method.Analysis.Method.CanonicalName, entry.Group)));
        Assert.Empty(ledger.Waiting);
        Assert.Empty(openings.Take(ledger, default));
        Assert.False(ledger.HasWork(default));
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var ledger = new TypeSwitchLedger();

        Assert.Throws<ArgumentNullException>(() => ledger.File(null!));
        Assert.Throws<ArgumentNullException>(() => ledger.File(null!, 0));
        Assert.Throws<ArgumentNullException>(() => ledger.Open(null!, 0));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchOpenings(null!));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchOpenings(new Planner()).Take(null!, default));
    }

    internal sealed class Planner : IRuntimeTypeFactsClosurePlanner
    {
        internal Dictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>> Planned { get; } = [];

        internal List<CliTypeIdentity[]> Seeds { get; } = [];

        public ImmutableArray<CliTypeIdentity> Plan(ImmutableArray<CliTypeIdentity> seeds, RuntimeTypeFactReads reads) =>
            throw new InvalidOperationException("the ledger plans incrementally");

        public ImmutableArray<CliTypeIdentity> Plan(ImmutableArray<CliTypeIdentity> seeds, RuntimeTypeFactsClosure known)
        {
            Seeds.Add([.. seeds]);
            return [.. seeds.SelectMany(seed => Planned.GetValueOrDefault(seed, []))];
        }
    }
}
