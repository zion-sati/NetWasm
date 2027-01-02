// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.Analysis.Fusion.Cleanups;
using NetWasm.Compiler.Analysis.Fusion.ReusedLocals;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion.Cleanups;

using static CleanupFixtures;
using static ObjectReplacementFixtures;
using static ShownBodies;

// Local 0 is given a new object, and local 1 that object first and something else later.
public sealed class UndisposedObjectRewriterTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ReachingStores Reaching = new(StoredSlots.LocalsAndTheirStart);

    // The cleanups at the offsets given have something to do.
    private static UndisposedObjectFinder Finder(params int[] busy) =>
        new(new LocalUseReader(), new Made(), new NonFallthroughEntryFinder(), new Cleanups(busy), Graphs, Reaching, new StoreWebFinder());

    private static CilMethodBody Rewrite(CilMethodBody body, params int[] busy) => new UndisposedObjectRewriter(Finder(busy)).Rewrite(body);

    private static CilBuilder Used(CilBuilder code) => code.Load(1).Op(CilOperation.Pop);

    // held = made; try { use(held); held = argument; use(held); } finally { if (held != null) held.Dispose(); }
    private static CilBuilder Start() => Used(new CilBuilder().New(0).Copy(0, 1));

    private static CilBuilder Other(CilBuilder code) => code.This().Local(CilOperation.StoreLocal, 1);

    private static CilBuilder Finally(CilBuilder code, int disposed = 1, string whereNull = "end of finally") => code.Load(1).Branch(CilOperation.BranchIfFalse, whereNull)
        .Label("dispose").Load(disposed).Call(Dispose, CilOperation.CallVirtual).Label("end of finally").Op(CilOperation.EndFinally);

    private static CilMethodBody Whole(CilExceptionRegionKind kind = CilExceptionRegionKind.Finally) =>
        Body(Finally(Used(Other(Start())).Branch(CilOperation.Leave, "end")).Label("end").Return(), Region(kind, 4, 7, 11, 5));

    [Fact]
    public void AnObjectWithNothingToDisposeOfGetsALocalOfItsOwn()
    {
        var body = Rewrite(Whole());

        Assert.Equal("NewObject StoreLocal:0 LoadLocal:0 StoreLocal:3 LoadNull StoreLocal:1 LoadLocal:3 Pop LoadArgument:0 StoreLocal:1 LoadLocal:1 Pop Leave->18 " +
            "LoadLocal:1 BranchIfFalse->17 LoadLocal:1 CallVirtual EndFinally Return", Show(body));
        Assert.Equal((CliValueKind.ManagedReference, Pair), (body.Locals[3], body.LocalSignatureTypes[3]));
        Assert.Equal((6, 7, 13, 5), body.ExceptionRegions.Select(static region => (region.TryOffset, region.TryLength, region.HandlerOffset, region.HandlerLength)).Single());
        Assert.Same(body, Rewrite(body));
    }

    // Each object of the two has a local, and code nothing reaches may read what it likes. The handler ends the method.
    [Fact]
    public void EachObjectHasItsOwn()
    {
        var code = Used(Start().Copy(0, 1)).Branch(CilOperation.Leave, "end").Label("end").Return().Load(1).Op(CilOperation.Pop).Op(CilOperation.Nop);

        var body = Rewrite(Body(Finally(code), Region(CilExceptionRegionKind.Finally, 4, 7, 14, 6)));

        Assert.Equal("NewObject StoreLocal:0 LoadLocal:0 StoreLocal:3 LoadNull StoreLocal:1 LoadLocal:3 Pop LoadLocal:0 StoreLocal:4 LoadNull StoreLocal:1 LoadLocal:4 Pop " +
            "Leave->15 Return LoadLocal:1 Pop Nop LoadLocal:1 BranchIfFalse->23 LoadLocal:1 CallVirtual EndFinally", Show(body));
    }

    // held = first or second; try { use(held); held = argument; use(held); } finally { … }: the load finds either object, so both go to one local if
    // their class is the same.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void ObjectsMadeAtTwoPlacesShareALocal(bool sameClass)
    {
        var start = new CilBuilder().New(0).New(2).Number(1).Branch(CilOperation.BranchIfTrue, "second").Copy(0, 1).Branch(CilOperation.Branch, "read")
            .Label("second").Copy(2, 1).Label("read");
        var body = Body(Finally(Used(Other(Used(start))).Branch(CilOperation.Leave, "end")).Label("end").Return(), Region(CilExceptionRegionKind.Finally, 4, 14, 18, 5));
        var finder = new UndisposedObjectFinder(new LocalUseReader(), new Made(sameClass ? Pair : CliTypeIdentity.SzArray(Pair)), new NonFallthroughEntryFinder(),
            new AnyCleanup(), Graphs, Reaching, new StoreWebFinder());

        var rewritten = new UndisposedObjectRewriter(finder).Rewrite(body);

        if (!sameClass)
        {
            Assert.Same(body, rewritten);
            return;
        }

        Assert.Equal("NewObject StoreLocal:0 NewObject StoreLocal:2 LoadInt32 BranchIfTrue->11 LoadLocal:0 StoreLocal:3 LoadNull StoreLocal:1 Branch->15 " +
            "LoadLocal:2 StoreLocal:3 LoadNull StoreLocal:1 LoadLocal:3 Pop LoadArgument:0 StoreLocal:1 LoadLocal:1 Pop Leave->27 " +
            "LoadLocal:1 BranchIfFalse->26 LoadLocal:1 CallVirtual EndFinally Return", Show(rewritten));
        Assert.Equal(body.Locals.Length + 1, rewritten.Locals.Length);
    }

    [Theory]
    [InlineData("there is something to dispose of")]
    [InlineData("a load finds either")]
    [InlineData("a load finds the start")]
    [InlineData("only the finally reads it")]
    [InlineData("the finally does more")]
    [InlineData("the finally tests nothing")]
    [InlineData("the finally calls for null")]
    [InlineData("the finally disposes another")]
    [InlineData("a catch reads it")]
    [InlineData("there is a filter")]
    [InlineData("there is no region")]
    [InlineData("its address is taken")]
    [InlineData("nothing else is stored")]
    [InlineData("only null is stored too")]
    [InlineData("the store is shared")]
    [InlineData("it is no new object")]
    [InlineData("it comes from no local")]
    public void AnyOtherObjectStays(string why)
    {
        CilExceptionRegion[] Protected(int tryLength, int handlerLength = 5, int start = 4) =>
            [Region(CilExceptionRegionKind.Finally, start, tryLength, start + tryLength, handlerLength)];
        CilBuilder End(CilBuilder code) => code.Label("end").Return();
        CilBuilder Leave(CilBuilder code) => code.Branch(CilOperation.Leave, "end");
        CilBuilder Inside() => Leave(Used(Other(Start())));
        var body = why switch
        {
            "a load finds either" => Body(End(Finally(Leave(Used(Other(Start().Number(1).Branch(CilOperation.BranchIfTrue, "either")).Label("either"))))), Protected(9)),
            "a load finds the start" => Body(End(Finally(Leave(Used(Other(Used(new CilBuilder().New(0).Number(1).Branch(CilOperation.BranchIfTrue, "read").Copy(0, 1)
                .Label("read"))))))), Protected(11, start: 2)),
            "only the finally reads it" => Body(End(Finally(Leave(Used(Other(new CilBuilder().New(0).Copy(0, 1)))))), Protected(5)),
            "the finally does more" => Body(End(Finally(Inside().Number(1).Op(CilOperation.Pop))), Protected(7, 7)),
            "the finally tests nothing" => Body(End(Inside().Load(1).Call(Dispose, CilOperation.CallVirtual).Op(CilOperation.EndFinally)), Protected(7, 3)),
            "the finally calls for null" => Body(End(Finally(Inside(), whereNull: "dispose")), Protected(7)),
            "the finally disposes another" => Body(End(Finally(Inside(), disposed: 2)), Protected(7)),
            "a catch reads it" => Whole(CilExceptionRegionKind.Catch),
            "there is a filter" => Whole() is var whole ? whole with
            {
                ExceptionRegions = [.. whole.ExceptionRegions, new(CilExceptionRegionKind.Filter, 5, 1, 9, 1, null, 8)],
            } : null!,
            "there is no region" => Whole() with { ExceptionRegions = [] },
            "its address is taken" => Body(End(Finally(Leave(Used(Other(Start())).Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop)))), Protected(9)),
            "nothing else is stored" => Body(End(Finally(Leave(Start()))), Protected(3)),
            "only null is stored too" => Body(End(Finally(Leave(Start().Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 1)))), Protected(5)),
            "the store is shared" => Body(End(Finally(Leave(Used(Other(Used(new CilBuilder().New(0).Number(1).Branch(CilOperation.BranchIfTrue, "store").Load(0)
                .Label("store").Local(CilOperation.StoreLocal, 1))))))), Protected(7, start: 6)),
            "it is no new object" => Body(End(Finally(Leave(Used(Other(Used(new CilBuilder().New(0).Copy(2, 1))))))), Protected(7)),
            "it comes from no local" => Body(End(Finally(Leave(Used(Other(Used(new CilBuilder().New(0).New(1))))))), Protected(7)),
            _ => Whole(),
        };

        Assert.Same(body, Rewrite(body, why == "there is something to dispose of" ? [14] : []));
    }

    // Of two that dispose one local, both must have nothing to do.
    [Theory]
    [InlineData(-1, true)]
    [InlineData(14, false)]
    [InlineData(20, false)]
    public void EveryFinallyOfTheLocalIsAsked(int busy, bool rewritten)
    {
        var code = Finally(Used(Other(Start())).Branch(CilOperation.Leave, "between")).Label("between").Branch(CilOperation.Leave, "end")
            .Load(1).Branch(CilOperation.BranchIfFalse, "last").Load(1).Call(Dispose, CilOperation.CallVirtual).Label("last").Op(CilOperation.EndFinally).Label("end").Return();
        var body = Body(code, Region(CilExceptionRegionKind.Finally, 4, 7, 11, 5), Region(CilExceptionRegionKind.Finally, 4, 13, 17, 5));

        Assert.Equal(rewritten, !ReferenceEquals(body, Rewrite(body, busy)));
    }

    [Fact]
    public void AMethodTooLargeToFollowStays() =>
        Assert.Empty(new UndisposedObjectFinder(new LocalUseReader(), new Made(), new NonFallthroughEntryFinder(), new Cleanups(), Graphs, new Unresolved(), new StoreWebFinder()).Find(Whole()));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var (uses, made, entries, cleanups, webs) = (new LocalUseReader(), new Made(), new NonFallthroughEntryFinder(), new Cleanups(), new StoreWebFinder());
        Assert.Throws<ArgumentNullException>(() => new UndisposedObjectFinder(null!, made, entries, cleanups, Graphs, Reaching, webs));
        Assert.Throws<ArgumentNullException>(() => new UndisposedObjectFinder(uses, null!, entries, cleanups, Graphs, Reaching, webs));
        Assert.Throws<ArgumentNullException>(() => new UndisposedObjectFinder(uses, made, null!, cleanups, Graphs, Reaching, webs));
        Assert.Throws<ArgumentNullException>(() => new UndisposedObjectFinder(uses, made, entries, null!, Graphs, Reaching, webs));
        Assert.Throws<ArgumentNullException>(() => new UndisposedObjectFinder(uses, made, entries, cleanups, null!, Reaching, webs));
        Assert.Throws<ArgumentNullException>(() => new UndisposedObjectFinder(uses, made, entries, cleanups, Graphs, null!, webs));
        Assert.Throws<ArgumentNullException>(() => new UndisposedObjectFinder(uses, made, entries, cleanups, Graphs, Reaching, null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!));
        Assert.Throws<ArgumentNullException>(() => new UndisposedObjectRewriter(null!));
        Assert.Throws<ArgumentNullException>(() => new UndisposedObjectRewriter(Finder()).Rewrite(null!));
    }

    // Local 2 holds a new object too where its class is given.
    private sealed class Made(CliTypeIdentity? second = null) : INewObjectLocalFinder
    {
        public IReadOnlyDictionary<int, CliTypeIdentity> Find(CilMethodBody body) =>
            second is null ? new Dictionary<int, CliTypeIdentity> { [0] = Pair } : new() { [0] = Pair, [2] = second };
    }

    private sealed class AnyCleanup : IEmptyCleanupClassifier
    {
        public bool IsEmpty(CilInstruction call, CliTypeIdentity type) => true;
    }

    private sealed class Cleanups(params int[] busy) : IEmptyCleanupClassifier
    {
        public bool IsEmpty(CilInstruction call, CliTypeIdentity type)
        {
            Assert.Equal((CilOperation.CallVirtual, Pair), (call.Operation, type));
            return !busy.Contains(call.Offset);
        }
    }

    private sealed class Unresolved : IReachingStores
    {
        public IReadOnlyDictionary<int, ImmutableArray<int>>? Resolve(ControlFlowGraph graph, IReadOnlySet<int> slots) => null;
    }
}
