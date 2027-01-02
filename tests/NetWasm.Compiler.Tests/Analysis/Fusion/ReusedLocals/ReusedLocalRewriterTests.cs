// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion.ReusedLocals;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.ReusedLocals;

using static ObjectReplacementFixtures;

// Locals 0 to 2 are the method's; those a rewrite adds come after them.
public sealed class ReusedLocalRewriterTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private readonly ReusedLocalRewriter _rewriter = new(Graphs, new LocalUseReader(), new ReachingStores(StoredSlots.LocalsAndTheirStart),
        new ObjectStoreFinder(new NewObjects()), new StoreWebFinder());

    // The stores and loads of locals the rewritten body has, in order.
    private string Rewrite(CilBuilder code) => Accesses(_rewriter.Rewrite(Body(code.Return())));

    private static string Accesses(CilMethodBody body) => string.Join(' ', body.Instructions
        .Where(static instruction => instruction.Operation is CilOperation.StoreLocal or CilOperation.LoadLocal or CilOperation.LoadLocalAddress)
        .Select(static instruction => (instruction.Operation == CilOperation.StoreLocal ? "=" : "") + ((CilOperand.Index)instruction.Operand).Value));

    private static CilBuilder Used(CilBuilder code, int local) => code.Load(local).Op(CilOperation.Pop);

    [Fact]
    public void ObjectsAMethodHoldsInTurnGetALocalEach() =>
        Assert.Equal("=3 3 3 =4 4", Rewrite(Used(Used(Used(new CilBuilder().New(0), 0), 0).New(0), 0)));

    [Fact]
    public void AMethodWithAnExceptionFilterStaysAsItIs()
    {
        var code = Used(Used(new CilBuilder().New(0), 0).New(0), 0).Branch(CilOperation.Leave, "end")
            .Op(CilOperation.Pop).Op(CilOperation.LoadInt32, 1).Op(CilOperation.EndFilter)
            .Op(CilOperation.Pop).Branch(CilOperation.Leave, "end").Label("end").Return();
        var body = Body(code, [new CilExceptionRegion(CilExceptionRegionKind.Filter, 0, 9, 12, 2, null, 9)]);

        Assert.Same(body, _rewriter.Rewrite(body));
    }

    [Fact]
    public void AnAddedLocalIsWhatTheOldOneWas()
    {
        var body = _rewriter.Rewrite(Body(Used(Used(new CilBuilder().New(1), 1).New(1), 1).Return()) with { LocalSignatureTypes = [Pair, Other, Pair] });

        Assert.Equal([Pair, Other, Pair, Other, Other], body.LocalSignatureTypes);
        Assert.Equal(Enumerable.Repeat(CliValueKind.ManagedReference, 5), body.Locals);
    }

    // The object of a copy, and of a copy that either of two objects reaches.
    [Fact]
    public void AnObjectComesThroughOtherLocals()
    {
        Assert.Equal("=1 1 =3 3 =0 0", Rewrite(Used(Used(new CilBuilder().New(1).Copy(1, 0), 0).Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 0), 0)));
        Assert.Equal("=1 =2 2 =1 1 =3 3 =0 0", Rewrite(Used(Used(new CilBuilder()
            .Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 1).Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "met")
            .New(2).Copy(2, 1).Label("met").Copy(1, 0), 0).Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 0), 0)));
    }

    // Two locals that only hold each other's value hold no new object.
    [Fact]
    public void WhatIsNoNewObjectStaysWhereItIs()
    {
        var nulls = new CilBuilder().Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 0);
        Assert.Equal("=0 0 =0 0", Rewrite(Used(Used(nulls, 0).Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 0), 0)));
        Assert.Equal("0 =1 1 =0 0 =1 1 =0", Rewrite(new CilBuilder().Copy(0, 1).Copy(1, 0).Copy(0, 1).Copy(1, 0)));
        // Only the object leaves the local.
        Assert.Equal("=0 0 =3 3", Rewrite(Used(Used(new CilBuilder().Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 0), 0).New(0), 0)));
    }

    // A load that may read either of two objects, or an object and what the local starts with.
    [Fact]
    public void ObjectsThatMeetShareALocal()
    {
        Assert.Equal("=0 =0 0", Rewrite(Used(new CilBuilder().New(0).Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "met").New(0).Label("met"), 0)));
        Assert.Equal("=0 0 =3 3", Rewrite(Used(Used(new CilBuilder().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "met").New(0).Label("met"), 0).New(0), 0)));
        // Loads that join what the ones before them kept apart: the first two objects, then the third.
        Assert.Equal("=3 3 =3 3 3 =4 4", Rewrite(Used(Used(Used(Used(new CilBuilder().New(0), 0)
            .Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "met").New(0), 0).Label("met"), 0).New(0), 0)));
    }

    // The handler may start before the second object is stored or after it.
    [Fact]
    public void AHandlerReadsWhatItsTryStored()
    {
        var code = new CilBuilder().New(0).New(0).Branch(CilOperation.Leave, "after").Op(CilOperation.Pop).Load(0).Op(CilOperation.Pop)
            .Branch(CilOperation.Leave, "after").Label("after").New(0);
        var body = Body(Used(code, 0).Return(),
            new CilExceptionRegion(CilExceptionRegionKind.Catch, TryOffset: 2, TryLength: 3, HandlerOffset: 5, HandlerLength: 4, PairKey, null));

        Assert.Equal("=3 =3 3 =4 4", Accesses(_rewriter.Rewrite(body)));
    }

    [Fact]
    public void ALocalWithOneStoreOrAnAddressOrAPinIsLeft()
    {
        var once = Body(Used(new CilBuilder().New(0), 0).Return());
        var addressed = Body(Used(Used(new CilBuilder().New(0), 0).New(0), 0).Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop).Return());
        var pinned = Body(Used(Used(new CilBuilder().New(0), 0).New(0), 0).Return()) with { PinnedLocals = [0] };

        Assert.All([once, addressed, pinned], body => Assert.Same(body, _rewriter.Rewrite(body)));
    }

    // A load no path reaches reads nothing.
    [Fact]
    public void CodeNothingReachesIsLeft() =>
        Assert.Equal("=3 3 =4 4 0", Rewrite(Used(Used(Used(new CilBuilder().New(0), 0).New(0), 0).Branch(CilOperation.Branch, "end"), 0).Label("end")));

    [Fact]
    public void AMethodTooLargeToFollowIsLeft()
    {
        var body = Body(Used(Used(new CilBuilder().New(0), 0).New(0), 0).Return());

        Assert.Same(body, new ReusedLocalRewriter(Graphs, new LocalUseReader(), new TooLarge(), new ObjectStoreFinder(new NewObjects()), new StoreWebFinder()).Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var uses = new LocalUseReader();
        var stores = new TooLarge();
        var objects = new ObjectStoreFinder(new NewObjects());
        var webs = new StoreWebFinder();

        Assert.Throws<ArgumentNullException>("graphs", () => new ReusedLocalRewriter(null!, uses, stores, objects, webs));
        Assert.Throws<ArgumentNullException>("uses", () => new ReusedLocalRewriter(Graphs, null!, stores, objects, webs));
        Assert.Throws<ArgumentNullException>("stores", () => new ReusedLocalRewriter(Graphs, uses, null!, objects, webs));
        Assert.Throws<ArgumentNullException>("objects", () => new ReusedLocalRewriter(Graphs, uses, stores, null!, webs));
        Assert.Throws<ArgumentNullException>("webs", () => new ReusedLocalRewriter(Graphs, uses, stores, objects, null!));
        Assert.Throws<ArgumentNullException>("body", () => _rewriter.Rewrite(null!));
    }

    private sealed class TooLarge : IReachingStores
    {
        public IReadOnlyDictionary<int, ImmutableArray<int>>? Resolve(ControlFlowGraph graph, IReadOnlySet<int> slots) => null;
    }
}
