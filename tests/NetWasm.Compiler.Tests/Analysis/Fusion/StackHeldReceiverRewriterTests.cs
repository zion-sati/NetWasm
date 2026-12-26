// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;
using static ShownBodies;

public sealed class StackHeldReceiverRewriterTests
{
    private static readonly NonFallthroughEntryFinder Entries = new();
    private static readonly StackValueConsumerFinder Consumers = new(new StackEffectResolver(new OperandMethodResolver()));
    private static readonly LocalUseReader Uses = new();
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ITypedStackValidator Stacks = ValidatedStacks.Create();
    private static readonly StackValueOriginAnalysis Origins = new();
    private static readonly InstanceFieldReader Fields = new();

    private static CilMethodBody Rewrite(CilMethodBody body) =>
        new StackHeldReceiverRewriter(Entries, Consumers, Uses, Graphs, Stacks, Origins, Fields).Rewrite(body);

    // What is on the stack waits while a branch is taken or not.
    private static CilBuilder Wait(CilBuilder code, string label) =>
        code.Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, label).Op(CilOperation.Nop).Label(label);

    // x.First = condition ? ... : 5
    [Fact]
    public void AnObjectThatWaitsUnderAValueIsLoadedRightBeforeItsFieldsStore()
    {
        var body = Rewrite(Body(Wait(new CilBuilder().New(0).Load(0), "made").Op(CilOperation.LoadInt32, 5)
            .Access(CilOperation.StoreField, First).Return()));

        Assert.Equal("NewObject StoreLocal:0 LoadInt32 BranchIfTrue->5 Nop LoadInt32 StoreLocal:3 LoadLocal:0 LoadLocal:3 StoreField Return",
            Show(body));
        Assert.Equal(CliValueKind.I4, body.Locals[3]);
        Assert.Equal(Int32, body.LocalSignatureTypes[3]);
    }

    // Each value has a local of its field's type.
    [Fact]
    public void EveryObjectThatWaitsIsMoved()
    {
        var body = Rewrite(Body(Wait(Wait(new CilBuilder().New(0).New(1).Load(0), "first").Op(CilOperation.LoadInt32, 5)
            .Access(CilOperation.StoreField, First).Load(1), "second").Op(CilOperation.LoadInt32, 6).Op(CilOperation.ConvertInt64)
            .Access(CilOperation.StoreField, Second).Return()));

        Assert.EndsWith("StoreLocal:4 LoadLocal:1 LoadLocal:4 StoreField Return", Show(body), StringComparison.Ordinal);
        Assert.Equal([CliValueKind.I4, CliValueKind.I8], body.Locals.Skip(3));
        Assert.Equal([Int32, Int64], body.LocalSignatureTypes.Skip(3));
    }

    // The local has another store, which runs only before or after the object waits.
    [Fact]
    public void AnObjectWhoseLocalIsStoredElsewhereIsMovedToo() =>
        Assert.Contains("StoreLocal:3 LoadLocal:0 LoadLocal:3 StoreField NewObject StoreLocal:0",
            Show(Rewrite(Body(Wait(new CilBuilder().New(0).Load(0), "made").Op(CilOperation.LoadInt32, 5)
                .Access(CilOperation.StoreField, First).New(0).Return()))), StringComparison.Ordinal);

    public static TheoryData<string> Kept() =>
    [
        "no field stored", "in one block", "address taken", "changed while it waits", "the value", "taken by another", "taken by two",
    ];

    [Theory]
    [MemberData(nameof(Kept))]
    public void AnyOtherLoadStays(string why)
    {
        var made = new CilBuilder().New(0);
        var body = Body((why switch
        {
            "no field stored" => Wait(made.Load(0), "made").Op(CilOperation.Pop),
            "in one block" => made.Load(0).Op(CilOperation.LoadInt32, 5).Access(CilOperation.StoreField, First),
            "address taken" => Stored(Wait(made.Load(0), "made")).Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop),
            "changed while it waits" => Stored(Wait(made.Load(0), "made").New(0)),
            "the value" => Wait(made.Op(CilOperation.LoadNull).Load(0), "made").Access(CilOperation.StoreField, Field(3, "Next", Pair)),
            "taken by another" => Wait(Stored(made.Load(0)).Load(0), "made").Op(CilOperation.Pop),
            _ => Stored(made.Load(0).Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "other")).Return()
                .Label("other").Op(CilOperation.Pop),
        }).Return());

        Assert.Same(body, Rewrite(body));
    }

    // The address of a struct whose field is stored to: only objects are replaced.
    [Fact]
    public void AnAddressThatWaitsStays()
    {
        var body = Body(Wait(new CilBuilder().Local(CilOperation.LoadLocal, 1), "made").Op(CilOperation.LoadInt32, 5)
            .Access(CilOperation.StoreField, First).Return());
        body = body with { Locals = body.Locals.SetItem(1, CliValueKind.ManagedAddress) };

        Assert.Same(body, Rewrite(body));
    }

    private static CilBuilder Stored(CilBuilder code) => code.Op(CilOperation.LoadInt32, 5).Access(CilOperation.StoreField, First);

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new StackHeldReceiverRewriter(null!, Consumers, Uses, Graphs, Stacks, Origins, Fields));
        Assert.Throws<ArgumentNullException>(() => new StackHeldReceiverRewriter(Entries, null!, Uses, Graphs, Stacks, Origins, Fields));
        Assert.Throws<ArgumentNullException>(() => new StackHeldReceiverRewriter(Entries, Consumers, null!, Graphs, Stacks, Origins, Fields));
        Assert.Throws<ArgumentNullException>(() => new StackHeldReceiverRewriter(Entries, Consumers, Uses, null!, Stacks, Origins, Fields));
        Assert.Throws<ArgumentNullException>(() => new StackHeldReceiverRewriter(Entries, Consumers, Uses, Graphs, null!, Origins, Fields));
        Assert.Throws<ArgumentNullException>(() => new StackHeldReceiverRewriter(Entries, Consumers, Uses, Graphs, Stacks, null!, Fields));
        Assert.Throws<ArgumentNullException>(() => new StackHeldReceiverRewriter(Entries, Consumers, Uses, Graphs, Stacks, Origins, null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }
}
