// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations.ObjectReplacement;
using NetWasm.Compiler.Analysis.Fusion;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Tests.Analysis.Allocations.ObjectReplacement;

namespace NetWasm.Compiler.Tests.Analysis.Fusion;

using static ObjectReplacementFixtures;
using static ShownBodies;

public sealed class StackHeldObjectRewriterTests
{
    private static readonly NonFallthroughEntryFinder Entries = new();
    private static readonly StackHoldReader Holds = new(new StackEffectResolver(new OperandMethodResolver()));
    private static readonly Constructions New = new();
    private static readonly LocalUseReader Uses = new();
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();
    private static readonly ITypedStackValidator Stacks = ValidatedStacks.Create();
    private static readonly StackValueOriginAnalysis Origins = new();
    private static readonly HeldObjectTakerReader Takers = new(new InstanceFieldReader(), new OperandMethodResolver());

    private static CilMethodBody Rewrite(CilMethodBody body) =>
        new StackHeldObjectRewriter(Entries, Holds, New, Uses, Graphs, Stacks, Origins, Takers).Rewrite(body);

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

    // Combine(x, 5, condition ? ... : ...)
    [Fact]
    public void AnObjectThatWaitsUnderACallsOtherArgumentsIsLoadedRightBeforeTheCall()
    {
        var body = Rewrite(Body(Wait(new CilBuilder().New(0).Load(0).Op(CilOperation.LoadInt32, 5), "made")
            .Op(CilOperation.LoadInt32, 6).Op(CilOperation.ConvertInt64).Op(CilOperation.Call, Combine).Return()));

        Assert.Equal("NewObject StoreLocal:0 LoadInt32 LoadInt32 BranchIfTrue->6 Nop LoadInt32 ConvertInt64 " +
            "StoreLocal:4 StoreLocal:3 LoadLocal:0 LoadLocal:3 LoadLocal:4 Call Return", Show(body));
        Assert.Equal([Int32, Int64], body.LocalSignatureTypes.Skip(3));
        Assert.Equal([CliValueKind.I4, CliValueKind.I8], body.Locals.Skip(3));
    }

    // Join(x, y, condition ? ... : ...): the one above is put back under the last argument first.
    [Fact]
    public void ObjectsThatWaitForOneCallAreBothMoved()
    {
        var body = Rewrite(Body(Wait(new CilBuilder().New(0).New(1).Load(0).Load(1), "made").Op(CilOperation.LoadInt32, 5)
            .Op(CilOperation.Call, Join).Return()));

        Assert.EndsWith("Nop LoadInt32 StoreLocal:5 LoadLocal:1 LoadLocal:5 StoreLocal:4 StoreLocal:3 LoadLocal:0 LoadLocal:3 LoadLocal:4 Call Return",
            Show(body), StringComparison.Ordinal);
        Assert.Equal([Pair, Int32, Int32], body.LocalSignatureTypes.Skip(3));
    }

    // Nothing is above the last argument.
    [Fact]
    public void AnObjectThatIsTheLastArgumentNeedsNoOtherLocal() =>
        Assert.Equal("NewObject StoreLocal:0 LoadInt32 BranchIfTrue->5 Nop LoadLocal:0 Call Return",
            Show(Rewrite(Body(Wait(new CilBuilder().New(0).Load(0), "made").Op(CilOperation.Call, Take).Return()))));

    private static readonly CilOperand.MethodInstance Combine = new(Method(2, "Combine", isStatic: true, Pair, Pair, Int32, Int64));
    private static readonly CilOperand.MethodInstance Join = new(Method(3, "Join", isStatic: true, Pair, Pair, Pair, Int32));
    private static readonly CliTypeIdentity NativeInt = CliTypeIdentity.Primitive("i", CliValueKind.NativeInt);
    private static readonly CilOperand.MethodInstance At = new(Method(5, "At", isStatic: true, Pair, Pair, NativeInt));
    private static readonly CilOperand.MethodInstance Take = new(Method(4, "Take", isStatic: true, Pair, Pair));

    public static TheoryData<string> Kept() =>
    [
        "taken by neither", "in one block", "an argument after another", "not a new object", "address taken", "changed while it waits", "the value", "taken by another", "taken by two", "a converted argument",
    ];

    [Theory]
    [MemberData(nameof(Kept))]
    public void AnyOtherLoadStays(string why)
    {
        var made = new CilBuilder().New(0);
        var body = Body((why switch
        {
            "taken by neither" => Wait(made.Load(0), "made").Op(CilOperation.Pop),
            "in one block" => made.Load(0).Op(CilOperation.LoadInt32, 5).Access(CilOperation.StoreField, First),
            "an argument after another" => made.New(1).Load(0).Load(1).Op(CilOperation.LoadInt32, 5).Op(CilOperation.Call, Join),
            "not a new object" => Stored(Wait(new CilBuilder().Op(CilOperation.LoadNull).Local(CilOperation.StoreLocal, 0).Load(0), "made")),
            "address taken" => Stored(Wait(made.Load(0), "made")).Local(CilOperation.LoadLocalAddress, 0).Op(CilOperation.Pop),
            "changed while it waits" => Stored(Wait(made.Load(0), "made").New(0)),
            "the value" => Wait(made.Op(CilOperation.LoadNull).Load(0), "made").Access(CilOperation.StoreField, Field(3, "Next", Pair)),
            "a converted argument" => Wait(made.Load(0), "made").Op(CilOperation.LoadInt32, 5).Op(CilOperation.Call, At),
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
        Assert.Throws<ArgumentNullException>(() => new StackHeldObjectRewriter(null!, Holds, New, Uses, Graphs, Stacks, Origins, Takers));
        Assert.Throws<ArgumentNullException>(() => new StackHeldObjectRewriter(Entries, null!, New, Uses, Graphs, Stacks, Origins, Takers));
        Assert.Throws<ArgumentNullException>(() => new StackHeldObjectRewriter(Entries, Holds, null!, Uses, Graphs, Stacks, Origins, Takers));
        Assert.Throws<ArgumentNullException>(() => new StackHeldObjectRewriter(Entries, Holds, New, null!, Graphs, Stacks, Origins, Takers));
        Assert.Throws<ArgumentNullException>(() => new StackHeldObjectRewriter(Entries, Holds, New, Uses, null!, Stacks, Origins, Takers));
        Assert.Throws<ArgumentNullException>(() => new StackHeldObjectRewriter(Entries, Holds, New, Uses, Graphs, null!, Origins, Takers));
        Assert.Throws<ArgumentNullException>(() => new StackHeldObjectRewriter(Entries, Holds, New, Uses, Graphs, Stacks, null!, Takers));
        Assert.Throws<ArgumentNullException>(() => new StackHeldObjectRewriter(Entries, Holds, New, Uses, Graphs, Stacks, Origins, null!));
        Assert.Throws<ArgumentNullException>(() => Rewrite(null!));
    }

    private sealed class Constructions : IReplaceableConstructionReader
    {
        public ReplaceableConstruction? Read(CilInstruction instruction) =>
            instruction.Operation == CilOperation.NewObject ? new(Pair, Constructor(1), []) : null;
    }
}
