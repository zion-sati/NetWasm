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

public sealed class StackHeldLoadRewriterTests
{
    private static readonly NonFallthroughEntryFinder Entries = new();
    private static readonly StackValueConsumerFinder Consumers =
        new(new StackValueTakerFinder(new StackEffectResolver(new OperandMethodResolver())));
    private static readonly LocalUseReader Uses = new();
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ITypedStackValidator Stacks = ValidatedStacks.Create();
    private static readonly StackValueOriginAnalysis Origins = new();

    private static CilMethodBody Rewrite(CilMethodBody body) =>
        new StackHeldLoadRewriter(Entries, Consumers, Uses, Graphs, Stacks, Origins).Rewrite(body);

    // What is on the stack waits while a branch is taken or not.
    private static CilBuilder Wait(CilBuilder code, string label) =>
        code.Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, label).Op(CilOperation.Nop).Label(label);

    // x = new Pair(), left on the stack across the branch, then y = x.
    [Fact]
    public void AnObjectThatWaitsAcrossABranchIsLoadedRightBeforeItsStore() =>
        Assert.Equal("NewObject StoreLocal:0 LoadInt32 BranchIfTrue->5 Nop LoadLocal:0 StoreLocal:1 Return",
            Show(Rewrite(Body(Wait(new CilBuilder().New(0).Load(0), "made").Local(CilOperation.StoreLocal, 1).Return()))));

    // Two wait, one over the other.
    [Fact]
    public void EveryObjectThatWaitsIsMoved() =>
        Assert.Equal("NewObject StoreLocal:0 NewObject StoreLocal:1 LoadInt32 BranchIfTrue->7 Nop LoadLocal:1 StoreLocal:2 LoadLocal:0 StoreLocal:3 Return",
            Show(Rewrite(FourLocals(Body(Wait(new CilBuilder().New(0).Load(0).New(1).Load(1), "made")
                .Local(CilOperation.StoreLocal, 2).Local(CilOperation.StoreLocal, 3).Return())))));

    // A branch that skips the store finds the local as it stays until the load is taken: only the store runs into the load.
    [Fact]
    public void ALoadABranchEntersIsMovedToo() =>
        Assert.Equal("LoadInt32 BranchIfTrue->4 NewObject StoreLocal:0 LoadInt32 BranchIfTrue->7 Nop LoadLocal:0 StoreLocal:1 Return",
            Show(Rewrite(Body(Wait(new CilBuilder().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "load").New(0).Label("load")
                .Load(0), "made").Local(CilOperation.StoreLocal, 1).Return()))));

    public static TheoryData<string> Kept() =>
    [
        "stored twice", "address taken", "a number", "loaded later", "stored in the same block", "taken by another", "taken by two",
        "meets another",
    ];

    [Theory]
    [MemberData(nameof(Kept))]
    public void AnyOtherLoadStays(string why)
    {
        var made = new CilBuilder().New(0);
        var body = Body((why switch
        {
            "stored twice" => Wait(made.Load(0).New(0), "made").Local(CilOperation.StoreLocal, 1),
            "address taken" => Wait(made.Load(0), "made").Local(CilOperation.StoreLocal, 1).Local(CilOperation.LoadLocalAddress, 0)
                .Op(CilOperation.Pop),
            "a number" => Wait(new CilBuilder().Op(CilOperation.LoadInt32, 1).Local(CilOperation.StoreLocal, 0).Load(0), "made")
                .Local(CilOperation.StoreLocal, 1),
            "loaded later" => Wait(made.Op(CilOperation.Nop).Load(0), "made").Local(CilOperation.StoreLocal, 1),
            "stored in the same block" => made.Copy(0, 1),
            "taken by another" => Wait(made.Load(0), "made").Op(CilOperation.Pop),
            "taken by two" => made.Load(0).Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "other")
                .Local(CilOperation.StoreLocal, 1).Return().Label("other").Local(CilOperation.StoreLocal, 2),
            _ => new CilBuilder().Op(CilOperation.LoadInt32, 1).Branch(CilOperation.BranchIfTrue, "none").New(0).Load(0)
                .Branch(CilOperation.Branch, "made").Label("none").Op(CilOperation.LoadNull).Label("made").Local(CilOperation.StoreLocal, 1),
        }).Return());
        if (why == "a number") body = body with { Locals = [CliValueKind.I4, CliValueKind.I4, CliValueKind.I4], LocalSignatureTypes = [Int32, Int32, Int32] };

        Assert.Same(body, Rewrite(body));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new StackHeldLoadRewriter(null!, Consumers, Uses, Graphs, Stacks, Origins));
        Assert.Throws<ArgumentNullException>(() => new StackHeldLoadRewriter(Entries, null!, Uses, Graphs, Stacks, Origins));
        Assert.Throws<ArgumentNullException>(() => new StackHeldLoadRewriter(Entries, Consumers, null!, Graphs, Stacks, Origins));
        Assert.Throws<ArgumentNullException>(() => new StackHeldLoadRewriter(Entries, Consumers, Uses, null!, Stacks, Origins));
        Assert.Throws<ArgumentNullException>(() => new StackHeldLoadRewriter(Entries, Consumers, Uses, Graphs, null!, Origins));
        Assert.Throws<ArgumentNullException>(() => new StackHeldLoadRewriter(Entries, Consumers, Uses, Graphs, Stacks, null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }

    private static CilMethodBody FourLocals(CilMethodBody body) =>
        body with { Locals = body.Locals.Add(CliValueKind.ManagedReference), LocalSignatureTypes = body.LocalSignatureTypes.Add(Pair) };
}
