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
        ledger.File(MethodAnalysis(Group(X)));

        Assert.True(ledger.HasWork(default));
        Assert.Null(ledger.TakeUnplanned(default));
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
    public void TheSeenTypesArePlannedOnlyWhileAGroupWaits()
    {
        var ledger = new TypeSwitchLedger();
        ledger.See(X);

        Assert.Null(ledger.TakeUnplanned(default));

        ledger.File(MethodAnalysis(Group(Y)));

        Assert.True(ledger.HasWork(default));
        Assert.Equal([X], ledger.TakeUnplanned(default)!.Seeds);
        Assert.False(ledger.HasWork(default));
        Assert.True(ledger.HasWork(new RuntimeTypeFactReads(ElementTypes: true)));
    }

    [Fact]
    public void AGroupOpensOnceItsTypeIsPlanned()
    {
        var ledger = new TypeSwitchLedger();
        ledger.File(MethodAnalysis(Group(Y)));

        ledger.SeePlanned(X);
        ledger.SeePlanned(Y);
        ledger.SeePlanned(Y);
        ledger.See(Y);

        Assert.True(ledger.CanMake(Y));
        Assert.Equal([Y], ledger.Opening);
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
        var openings = new TypeSwitchOpenings(planner, new Constructions());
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

    // A lookup of an instantiation of Box<> opens the comparisons with every instantiation of it, by name, and with what its
    // facts name; those with other types, and with instantiations of other definitions, still wait.
    [Fact]
    public void ALookupOpensItsDefinitionsInstantiationsAndWhatTheirFactsName()
    {
        var (box, other, unseen) = (Named("Box`1"), Named("Other`1"), Named("Unseen`1"));
        CliTypeIdentity Of(CliTypeIdentity definition, CliTypeIdentity argument) => CliTypeIdentity.GenericInstantiation(definition, [argument]);
        var ledger = new TypeSwitchLedger();
        var planner = new Planner { Planned = { [Y] = [Z] } };
        var openings = new TypeSwitchOpenings(planner, new Constructions { [box] = new([box, other], [Y]) });
        var analysis = MethodAnalysis(Group(Of(box, Y)), Group(Of(unseen, X)), Group(Of(box, X)), Group(X), Group(Of(other, X)),
            Group(Y), Group(Z), Group(CliTypeIdentity.SzArray(Of(box, X))));
        ledger.File(analysis);
        Assert.Empty(openings.Take(ledger, default));

        ledger.LookUp(box);
        ledger.LookUp(box);

        Assert.True(ledger.LooksUp);
        Assert.True(ledger.HasWork(default));
        Assert.Equal([2, 0, 4, 5, 6], openings.Take(ledger, default).Select(entry => entry.Group));
        Assert.Equal([Of(unseen, X), X, CliTypeIdentity.SzArray(Of(box, X))], ledger.Waiting.Keys);
        Assert.False(ledger.HasWork(default));
        Assert.False(ledger.Scans);

        // A comparison met later opens at once, and one definition is read once.
        ledger.File(MethodAnalysis(token: 2, Group(Of(other, Y))));
        Assert.Equal([Of(other, Y)], ledger.Opening);
        ledger.LookUp(box);
        Assert.Empty(ledger.TakeLookedUp());
        ledger.OpenConstructions(other);
        Assert.Single(ledger.Opening);
    }

    [Fact]
    public void RejectsMissingArguments()
    {
        var ledger = new TypeSwitchLedger();

        Assert.Throws<ArgumentNullException>(() => ledger.File(null!));
        Assert.Throws<ArgumentNullException>(() => ledger.File(null!, 0));
        Assert.Throws<ArgumentNullException>(() => ledger.Open(null!, 0));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchOpenings(null!, new Constructions()));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchOpenings(new Planner(), null!));
        Assert.Throws<ArgumentNullException>(() => new TypeSwitchOpenings(new Planner(), new Constructions()).Take(null!, default));
    }

    // What each definition's facts name.
    private sealed class Constructions : Dictionary<CliTypeIdentity, ConstructionFacts>, IConstructionFactsReader
    {
        public ConstructionFacts Read(CliTypeIdentity definition) => this[definition];
    }

    internal sealed class Planner : IRuntimeTypeFactsClosurePlanner
    {
        internal Dictionary<CliTypeIdentity, ImmutableArray<CliTypeIdentity>> Planned { get; } = [];

        internal List<CliTypeIdentity[]> Seeds { get; } = [];

        public ImmutableArray<CliTypeIdentity> Plan(ImmutableArray<CliTypeIdentity> seeds, RuntimeTypeFactReads reads) =>
            throw new InvalidOperationException("the openings plan incrementally");

        public ImmutableArray<CliTypeIdentity> Plan(ImmutableArray<CliTypeIdentity> seeds, RuntimeTypeFactsClosure known)
        {
            Seeds.Add([.. seeds]);
            return [.. seeds.SelectMany(seed => Planned.GetValueOrDefault(seed, []))];
        }
    }
}
