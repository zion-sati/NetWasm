// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Allocations;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Allocations;

public sealed class UnreachedStoreRewriterTests
{
    private static readonly IControlFlowGraphBuilder Graphs = new ControlFlowGraphBuilderFactory().Create();

    // The first store is written over before the load.
    [Fact]
    public void AStoreNoLoadReadsIsPopped()
    {
        var body = Body([Null(), Store(0), Null(), Store(0), Load(0), Pop(), Return()]);

        Assert.Equal([1], Popped(body));
    }

    // Each leaves the store to the other path's load.
    [Fact]
    public void AStoreOnePathReadsStays()
    {
        var body = Body([Null(), Store(0), Argument(), If(7), Null(), Store(0), Return(), Load(0), Pop(), Return()]);

        Assert.Equal([5], Popped(body));
    }

    // Local 0 is reset in the finally as a replaced iterator's Dispose does, and read after the try or not.
    [Theory]
    [InlineData(false, new[] { 6 })]
    [InlineData(true, new int[0])]
    public void AStoreInAFinallyStaysForTheCodeItsLeavesReach(bool readAfter, int[] popped)
    {
        var body = Body(
            [Null(), Store(0), Load(0), Pop(), Leave(8), Null(), Store(0), (CilOperation.EndFinally, new CilOperand.None()), readAfter ? Load(0) : Null(), Pop(), Return()],
            [new CilExceptionRegion(CilExceptionRegionKind.Finally, 2, 3, 5, 3, null, null)]);

        Assert.Equal(popped, Popped(body));
    }

    // The store before the throw is read by the handler alone.
    [Fact]
    public void AStoreAHandlerReadsStays()
    {
        var body = Body(
            [Null(), Store(0), Null(), (CilOperation.Throw, new CilOperand.None()), Pop(), Load(0), Pop(), Leave(8), Return()],
            [new CilExceptionRegion(CilExceptionRegionKind.Catch, 0, 4, 4, 4, new(ValidationTestData.Assembly, 0x02000001), null)]);

        Assert.Empty(Popped(body));
    }

    // The store that AStoreNoLoadReadsIsPopped drops.
    [Fact]
    public void AMethodWithAnExceptionFilterStaysAsItIs()
    {
        var body = Body(
            [Null(), Store(0), Null(), Store(0), Load(0), Pop(), Leave(12), Pop(), (CilOperation.LoadInt32, new CilOperand.ConstantI4(1)),
                (CilOperation.EndFilter, new CilOperand.None()), Pop(), Leave(12), Return()],
            [new CilExceptionRegion(CilExceptionRegionKind.Filter, 0, 7, 10, 2, null, 7)]);

        Assert.Empty(Popped(body));
    }

    // What a pinned local holds stays alive until the local is overwritten, read or not.
    [Fact]
    public void APinnedLocalsStoresStay()
    {
        var body = Body([Null(), Store(0), Null(), Store(1), Return()]) with { PinnedLocals = [0] };

        Assert.Equal([3], Popped(body));
    }

    // Whatever holds the address may read the local; an argument is no local.
    [Fact]
    public void AnAddressedLocalsStoresAndAnArgumentsStay()
    {
        var addressed = Body([(CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Pop(), Null(), Store(0), Return()]);
        var argument = Body([Null(), (CilOperation.StoreArgument, new CilOperand.Index(0)), Return()]);

        Assert.Empty(Popped(addressed));
        Assert.Empty(Popped(argument));
    }

    // Another local's stores are dropped beside the addressed one's.
    [Fact]
    public void OnlyTheAddressedLocalIsLeft()
    {
        var body = Body([(CilOperation.LoadLocalAddress, new CilOperand.Index(0)), Pop(), Null(), Store(0), Null(), Store(1), Return()]);

        Assert.Equal([5], Popped(body));
    }

    [Fact]
    public void ABodyTooLargeToFollowIsKept()
    {
        var body = Body([Null(), Store(0), Return()]);

        Assert.Same(body, new UnreachedStoreRewriter(Graphs, new TooLarge(), new AddressTakenVariableFinder()).Rewrite(body));
    }

    [Fact]
    public void EveryDependencyAndTheBodyAreRequired()
    {
        var stores = new ReachingStores(StoredSlots.Locals);
        var addresses = new AddressTakenVariableFinder();

        Assert.Throws<ArgumentNullException>(() => new UnreachedStoreRewriter(null!, stores, addresses));
        Assert.Throws<ArgumentNullException>(() => new UnreachedStoreRewriter(Graphs, null!, addresses));
        Assert.Throws<ArgumentNullException>(() => new UnreachedStoreRewriter(Graphs, stores, null!));
        Assert.Throws<ArgumentNullException>(() => Rewriter().Rewrite(null!));
    }

    // The stores the rule pops; nothing else changes, and a body without one is the same object.
    private static int[] Popped(CilMethodBody body)
    {
        var rewritten = Rewriter().Rewrite(body);
        int[] popped = [.. Enumerable.Range(0, body.Instructions.Length).Where(index => rewritten.Instructions[index] != body.Instructions[index])];
        Assert.All(popped, index => Assert.Equal((CilOperation.StoreLocal, CilOperation.Pop),
            (body.Instructions[index].Operation, rewritten.Instructions[index].Operation)));
        if (popped.Length == 0) Assert.Same(body, rewritten);
        return popped;
    }

    private static UnreachedStoreRewriter Rewriter() => new(Graphs, new ReachingStores(StoredSlots.Locals), new AddressTakenVariableFinder());

    private static (CilOperation, CilOperand) Null() => (CilOperation.LoadNull, new CilOperand.None());

    private static (CilOperation, CilOperand) Pop() => (CilOperation.Pop, new CilOperand.None());

    private static (CilOperation, CilOperand) Return() => (CilOperation.Return, new CilOperand.None());

    private static (CilOperation, CilOperand) Argument() => (CilOperation.LoadArgument, new CilOperand.Index(0));

    private static (CilOperation, CilOperand) Load(int local) => (CilOperation.LoadLocal, new CilOperand.Index(local));

    private static (CilOperation, CilOperand) Store(int local) => (CilOperation.StoreLocal, new CilOperand.Index(local));

    private static (CilOperation, CilOperand) If(int target) => (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(target));

    private static (CilOperation, CilOperand) Leave(int target) => (CilOperation.Leave, new CilOperand.BranchTarget(target));

    private static CilMethodBody Body((CilOperation Operation, CilOperand Operand)[] operations, ImmutableArray<CilExceptionRegion> regions = default)
    {
        var definition = new MethodDefinitionModel(new(ValidationTestData.Assembly, 0x06000001), new(ValidationTestData.Assembly, 0x02000001),
            "Stores", true, MethodSignatureModel.Create(CliValueKind.Void, CliValueKind.I4), 1);
        return new CilMethodBody(definition, 2, [CliValueKind.ManagedReference, CliValueKind.ManagedReference],
            [.. operations.Select(static (operation, offset) => new CilInstruction(offset, offset + 1, operation.Operation, operation.Operand))])
        {
            ExceptionRegions = regions.IsDefault ? [] : regions,
        };
    }

    private sealed class TooLarge : IReachingStores
    {
        public IReadOnlyDictionary<int, ImmutableArray<int>>? Resolve(ControlFlowGraph graph, IReadOnlySet<int> slots) => null;
    }
}
