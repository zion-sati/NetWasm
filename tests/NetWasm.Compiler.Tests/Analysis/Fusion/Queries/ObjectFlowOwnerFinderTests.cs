// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion.Queries;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Queries;

using static ObjectReplacementFixtures;
using static QueryBodies;

// Where makes the query's object of the one argument it takes, Read gives an object for one, Count a number, Zip an object
// for two. Each instruction's line is ten times its place.
public sealed class ObjectFlowOwnerFinderTests
{
    private static readonly MethodInstanceModel Where = Taking("Where", CliValueKind.ManagedReference, Pair);
    private static readonly MethodInstanceModel Read = Taking("Read", CliValueKind.ManagedReference, Pair);
    private static readonly MethodInstanceModel Count = Taking("Count", CliValueKind.I4, Pair);
    private static readonly MethodInstanceModel Doubled = Taking("Doubled", CliValueKind.I4, CliTypeIdentity.FromStackKind(CliValueKind.I4));
    private static readonly MethodInstanceModel Zip = Taking("Zip", CliValueKind.ManagedReference, Pair, Pair);
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ITypedStackValidator Stacks = ValidatedStacks.Create();

    private static string[] Find(CilBuilder code, params int[] calls)
    {
        var body = Lined(code, [.. Enumerable.Range(0, 32).Select(static index => index * 10)]);
        return
        [
            .. Finder().Find(body, [.. calls.Select(static call => new QueryCalls([call], [call * 10]))])
                .Select(static lines => string.Join(",", lines.Order())),
        ];
    }

    private static ObjectFlowOwnerFinder Finder() => new(new OperandMethodResolver(), Graphs, Stacks, new StackValueOriginAnalysis(), new LocalUseReader());

    // list.Count(p) + array.Count(p) in one statement, each call with a line of its own.
    [Fact]
    public void TheCallThatTakesTheObjectIsTheQuerysAndWhatTakesItsNumberIsNot() =>
        Assert.Equal(["10,20", "40,50"],
            Find(new CilBuilder().Load(0).Call(Where).Call(Count).Load(1).Call(Where).Call(Count).Op(CilOperation.Add).Op(CilOperation.Pop).Return(), 1, 4));

    [Fact]
    public void ACallThatTakesTheNumberIsNotTheQuerys() =>
        Assert.Equal(["10,20"], Find(new CilBuilder().Load(0).Call(Where).Call(Count).Call(Doubled).Op(CilOperation.Pop).Return(), 1));

    // var q = list.Where(p); then q read twice, and what the reading gives.
    [Fact]
    public void ALocalWithOneStoreHandsTheObjectToEachThatLoadsIt() =>
        Assert.Equal(["10,40,50,80"],
            Find(new CilBuilder().Load(0).Call(Where).Local(CilOperation.StoreLocal, 1).Load(1).Call(Read).Call(Count).Op(CilOperation.Pop).Load(1).Call(Count).Op(CilOperation.Pop).Return(), 1));

    [Fact]
    public void ALocalStoredToTwiceHandsNothingOn() =>
        Assert.Equal(["10"],
            Find(new CilBuilder().Load(0).Call(Where).Local(CilOperation.StoreLocal, 1).Copy(0, 1).Load(1).Call(Count).Op(CilOperation.Pop).Return(), 1));

    [Theory]
    [InlineData(CilOperation.CastClass)]
    [InlineData(CilOperation.IsInstance)]
    public void ACastHandsTheObjectOn(CilOperation cast) =>
        Assert.Equal(["10,30"],
            Find(new CilBuilder().Load(0).Call(Where).Op(cast, new CilOperand.TypeIdentity(Pair)).Call(Count).Op(CilOperation.Pop).Return(), 1));

    [Fact]
    public void BothThatTakeADuplicateHaveIt() =>
        Assert.Equal(["10,30,50"],
            Find(new CilBuilder().Load(0).Call(Where).Op(CilOperation.Duplicate).Call(Count).Op(CilOperation.Pop).Call(Count).Op(CilOperation.Pop).Return(), 1));

    [Fact]
    public void ACallTwoQueriesGoToIsBoths() =>
        Assert.Equal(["10,40", "30,40"],
            Find(new CilBuilder().Load(0).Call(Where).Load(1).Call(Where).Call(Zip).Op(CilOperation.Pop).Return(), 1, 3));

    // q = q.Read() in a loop: what it gives comes back to it.
    [Fact]
    public void AnObjectThatGoesRoundEnds() =>
        Assert.Equal(["10,40"], Find(new CilBuilder().Load(1).Call(Read).Local(CilOperation.StoreLocal, 1).Load(1).Call(Count).Op(CilOperation.Pop).Return(), 1));

    [Fact]
    public void ACallNothingReachesHasItsOwnLine() =>
        Assert.Equal(["20"], Find(new CilBuilder().Branch(CilOperation.Branch, "end").Load(0).Call(Where).Op(CilOperation.Pop).Label("end").Return(), 2));

    // Nothing is known of what it gives.
    [Fact]
    public void ACallToAnUnknownMethodHandsNothingOn()
    {
        var body = Lined(new CilBuilder().Load(0).Call(Where).Call(Read).Call(Count).Op(CilOperation.Pop).Return(), 0, 10, 20, 30, 40, 50);

        Assert.Equal([10, 20], new ObjectFlowOwnerFinder(new Unknown(), Graphs, Stacks, new StackValueOriginAnalysis(), new LocalUseReader())
            .Find(body, [new QueryCalls([1], [10])])[0].Order());
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var (methods, origins, locals) = (new OperandMethodResolver(), new StackValueOriginAnalysis(), new LocalUseReader());

        Assert.Throws<ArgumentNullException>("calledMethods", () => new ObjectFlowOwnerFinder(null!, Graphs, Stacks, origins, locals));
        Assert.Throws<ArgumentNullException>("graphs", () => new ObjectFlowOwnerFinder(methods, null!, Stacks, origins, locals));
        Assert.Throws<ArgumentNullException>("stacks", () => new ObjectFlowOwnerFinder(methods, Graphs, null!, origins, locals));
        Assert.Throws<ArgumentNullException>("origins", () => new ObjectFlowOwnerFinder(methods, Graphs, Stacks, null!, locals));
        Assert.Throws<ArgumentNullException>("locals", () => new ObjectFlowOwnerFinder(methods, Graphs, Stacks, origins, null!));
        Assert.Throws<ArgumentNullException>("body", () => Finder().Find(null!, []));
    }

    private sealed class Unknown : ICalledMethodResolver
    {
        public MethodInstanceModel? Resolve(CilInstruction instruction) => null;
    }
}
