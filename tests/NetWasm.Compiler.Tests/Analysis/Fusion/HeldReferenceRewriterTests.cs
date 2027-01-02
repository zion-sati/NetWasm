// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;
using static ShownBodies;

public sealed class HeldReferenceRewriterTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ControlFlowDominanceAnalyzer Dominance = new(new DominatorTreeBuilder());
    private static readonly NonFallthroughEntryFinder Entries = new();

    private static CilMethodBody Rewrite(CilMethodBody body) =>
        new HeldReferenceRewriter(Graphs, Dominance, Entries, new LocalUseReader(), new StoreReachDecider()).Rewrite(body);

    private static string Rewritten(CilBuilder code, params CilExceptionRegion[] regions) => Show(Rewrite(Body(code, regions)));

    private static CilBuilder Hold(CilBuilder code, int from, int local) =>
        code.Load(from).Access(CilOperation.LoadFieldAddress, First).Local(CilOperation.StoreLocal, local);

    private static CilBuilder Take(CilBuilder code, int local) => code.Load(local).Op(CilOperation.Pop);

    // Local 0 is given an object, local 1 the address of its field, which is taken again at each load.
    [Fact]
    public void AFieldsAddressIsTakenAgainAtEachLoad() =>
        Assert.Equal("NewObject StoreLocal:0 LoadLocal:0 LoadFieldAddress Pop LoadLocal:0 LoadFieldAddress Pop LoadLocal:0 LoadFieldAddress Pop Return",
            Rewritten(Take(Take(Hold(new CilBuilder().New(0), 0, 1), 1), 1).Return()));

    [Fact]
    public void AFieldOfAFieldAndAnArgumentAreTakenAgain() =>
        Assert.Equal("LoadArgument:0 LoadFieldAddress LoadFieldAddress Pop LoadArgument:0 LoadFieldAddress LoadFieldAddress Pop Return",
            Rewritten(Take(new CilBuilder().Local(CilOperation.LoadArgument, 0).Access(CilOperation.LoadFieldAddress, First)
                .Access(CilOperation.LoadFieldAddress, First).Local(CilOperation.StoreLocal, 1), 1).Return()));

    // `y = x; z = y;` loads x for each.
    [Fact]
    public void AnObjectCopiedFromLocalToLocalIsLoadedFromTheFirst() =>
        Assert.Equal("NewObject StoreLocal:0 LoadLocal:0 Pop LoadLocal:0 Pop LoadLocal:0 Pop Return",
            Rewritten(Take(new CilBuilder().New(0).Copy(0, 1).Copy(1, 2), 2).Return()));

    // `x as T` that every object passes is a nop between the load and the store.
    [Fact]
    public void ANopBeforeTheStoreIsSteppedOver() =>
        Assert.Equal("LoadArgument:0 Nop Pop LoadArgument:0 Pop Return",
            Rewritten(Take(new CilBuilder().Local(CilOperation.LoadArgument, 0).Op(CilOperation.Nop).Local(CilOperation.StoreLocal, 1), 1).Return()));

    // The second local's store comes first in the body: it repeats the load of the one the other gives it.
    [Fact]
    public void AChainWrittenBackwardsIsFollowedOneStepAtATime()
    {
        var body = Rewrite(Body(Take(new CilBuilder().New(0).Branch(CilOperation.Branch, "first").Label("second").Copy(1, 2), 2).Return()
            .Label("first").Copy(0, 1).Branch(CilOperation.Branch, "second")));

        Assert.Equal("NewObject StoreLocal:0 Branch->8 LoadLocal:1 Pop LoadLocal:1 Pop Return LoadLocal:0 StoreLocal:1 Branch->3", Show(body));
        Assert.Equal("NewObject StoreLocal:0 Branch->8 LoadLocal:0 Pop LoadLocal:0 Pop Return LoadLocal:0 Pop Branch->3", Show(Rewrite(body)));
    }

    // foreach's finally loads what was stored before its try.
    [Fact]
    public void AHandlerSeesWhatWasStoredBeforeItsRegion() =>
        Assert.Equal("NewObject StoreLocal:0 LoadLocal:0 Pop Leave->7 LoadLocal:0 EndFinally Return",
            Rewritten(new CilBuilder().New(0).Copy(0, 1).Branch(CilOperation.Leave, "end").Load(1).Op(CilOperation.EndFinally)
                .Label("end").Return(), new CilExceptionRegion(CilExceptionRegionKind.Finally, 4, 1, 5, 2, null, null)));

    public static TheoryData<string> Kept() =>
    [
        "stored twice", "address taken", "never loaded", "number", "not an object's", "entered at the store", "entered at the address",
        "source stored twice", "source's address taken", "source never stored", "argument stored", "argument's address taken",
        "loaded where the store may not have run", "source stored in one arm", "unreachable", "pinned", "pinned address",
    ];

    [Theory]
    [MemberData(nameof(Kept))]
    public void AnyOtherLocalStays(string why)
    {
        CilBuilder Argument(CilBuilder code) => Take(code.Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 1), 1);
        var body = Body(why switch
        {
            "stored twice" => Take(new CilBuilder().New(0).Copy(0, 1).Copy(0, 1), 1).Return(),
            "address taken" => Take(new CilBuilder().New(0).Copy(0, 1).Local(CilOperation.LoadLocalAddress, 1).Op(CilOperation.Pop), 1).Return(),
            "never loaded" => new CilBuilder().New(0).Copy(0, 1).Return(),
            "number" => Take(new CilBuilder().New(0).Copy(0, 3), 3).Return(),
            "not an object's" => Take(new CilBuilder().Op(CilOperation.LoadNull).Access(CilOperation.LoadFieldAddress, First)
                .Local(CilOperation.StoreLocal, 1), 1).Return(),
            // Null comes from the other arm, so the load before the store is only one of the two values.
            "entered at the store" => Take(new CilBuilder().New(0).Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "other").Load(0)
                .Label("store").Local(CilOperation.StoreLocal, 1), 1).Return()
                .Label("other").Op(CilOperation.LoadNull).Branch(CilOperation.Branch, "store"),
            "entered at the address" => Take(new CilBuilder().New(0).Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "other").Load(0)
                .Label("address").Access(CilOperation.LoadFieldAddress, First).Local(CilOperation.StoreLocal, 1), 1).Return()
                .Label("other").Op(CilOperation.LoadNull).Branch(CilOperation.Branch, "address"),
            "source stored twice" => Take(new CilBuilder().New(0).Copy(0, 1).New(0), 1).Return(),
            "source's address taken" => Take(new CilBuilder().New(0).Copy(0, 1).Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop), 1).Return(),
            "source never stored" => Take(new CilBuilder().Copy(0, 1), 1).Return(),
            "argument stored" => Argument(new()).Op(CilOperation.LoadNull).Local(CilOperation.StoreArgument, 0).Return(),
            "argument's address taken" => Argument(new CilBuilder().Local(CilOperation.LoadArgumentAddress, 0).Op(CilOperation.Pop)).Return(),
            "loaded where the store may not have run" => Take(new CilBuilder().New(0).Op(CilOperation.LoadInt32, 1)
                .Branch(CilOperation.BranchIfTrue, "past").Copy(0, 1).Label("past"), 1).Return(),
            "source stored in one arm" => Take(new CilBuilder().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "past")
                .New(0).Label("past").Copy(0, 1), 1).Return(),
            // Once the pointer is taken, only the pinned local keeps the object.
            "pinned" => Take(new CilBuilder().New(0).Copy(0, 1), 1).Return(),
            "pinned address" => Take(Hold(new CilBuilder().New(0), 0, 1), 1).Return(),
            _ => Take(new CilBuilder().New(0).Return().Copy(0, 1), 1).Return(),
        }) with
        {
            Locals = [CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.ManagedReference, CliValueKind.I4],
            LocalSignatureTypes = [Pair, Pair, Pair, Int32],
            PinnedLocals = why.StartsWith("pinned", StringComparison.Ordinal) ? [1] : [],
        };

        Assert.Same(body, Rewrite(body));
    }

    // Another argument that changes does not matter.
    [Fact]
    public void AnArgumentTheBodyKeepsIsLoadedAgain() =>
        Assert.Equal("LoadNull StoreArgument:1 LoadArgument:0 Pop LoadArgument:0 Pop Return",
            Rewritten(Take(new CilBuilder().Op(CilOperation.LoadNull).Local(CilOperation.StoreArgument, 1)
                .Local(CilOperation.LoadArgument, 0).Local(CilOperation.StoreLocal, 1), 1).Return()));

    [Fact]
    public void EveryArgumentIsRequired()
    {
        var uses = new LocalUseReader();
        var stores = new StoreReachDecider();

        Assert.Throws<ArgumentNullException>(() => new HeldReferenceRewriter(null!, Dominance, Entries, uses, stores));
        Assert.Throws<ArgumentNullException>(() => new HeldReferenceRewriter(Graphs, null!, Entries, uses, stores));
        Assert.Throws<ArgumentNullException>(() => new HeldReferenceRewriter(Graphs, Dominance, null!, uses, stores));
        Assert.Throws<ArgumentNullException>(() => new HeldReferenceRewriter(Graphs, Dominance, Entries, null!, stores));
        Assert.Throws<ArgumentNullException>(() => new HeldReferenceRewriter(Graphs, Dominance, Entries, uses, null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }
}
