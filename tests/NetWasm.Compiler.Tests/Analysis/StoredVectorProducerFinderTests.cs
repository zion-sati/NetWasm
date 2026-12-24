// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis;

using static ConstantVectorTestSupport;

// The instruction that pushed the value each store takes: the vector load right before it, or what the typed entry
// stacks name, which are built only for a body that needs them and then once.
public sealed class StoredVectorProducerFinderTests
{
    private readonly CountingGraphs _graphs = new(new ControlFlowGraphBuilderFactory().Create());
    private readonly CountingStacks _stacks = new(Validator());

    [Fact]
    public void ConstructorAndMethodRejectMissingArguments()
    {
        Assert.Throws<ArgumentNullException>(() => new StoredVectorProducerFinder(null!, _stacks));
        Assert.Throws<ArgumentNullException>(() => new StoredVectorProducerFinder(_graphs, null!));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(null!, []));
        Assert.Throws<ArgumentNullException>(() => Finder().Find(Body([]), null!));
    }

    [Fact]
    public void NoStoresNeedNoStacks()
    {
        Assert.Empty(Finder().Find(Body([Vector(), Op(CilOperation.StoreLocal, new CilOperand.Index(0))]), []));
        Assert.Equal(0, _graphs.Built);
    }

    // `ldarg; ldvec; stloc`: the load is right before the store, so no stack is built.
    [Fact]
    public void AStoreRightAfterAVectorLoadTakesThatLoad()
    {
        var producers = Finder().Find(Body([Vector(), Op(CilOperation.StoreLocal, new CilOperand.Index(0))]), [2]);

        Assert.Equal(1, Assert.Single(producers).Value);
        Assert.Equal(0, _graphs.Built);
        Assert.Equal(0, _stacks.Validated);
    }

    // `ldarg; ldvec; ldvec; stloc 1; stloc 0`: the last store takes the first load, past the other store.
    [Fact]
    public void AStoreFurtherFromItsLoadIsFoundInTheEntryStacks()
    {
        var body = Body([Vector(), Vector(), Op(CilOperation.StoreLocal, new CilOperand.Index(1)), Op(CilOperation.StoreLocal, new CilOperand.Index(0))], locals: 2);

        var producers = Finder().Find(body, [4]);

        Assert.Equal(1, Assert.Single(producers).Value);
        Assert.Equal(4, Assert.Single(producers).Key);
    }

    [Fact]
    public void StoresOfBothKindsAreAnsweredAndTheStacksAreBuiltOnce()
    {
        var body = Body([Vector(), Vector(), Op(CilOperation.StoreLocal, new CilOperand.Index(1)), Op(CilOperation.StoreLocal, new CilOperand.Index(0))], locals: 2);

        var producers = Finder().Find(body, [3, 4, 4]);

        Assert.Equal(2, producers[3]);
        Assert.Equal(1, producers[4]);
        Assert.Equal(2, producers.Count);
        Assert.Equal(1, _graphs.Built);
        Assert.Equal(1, _stacks.Validated);
    }

    // A value pushed before a branch into the store is not the store's producer: the store is entered from elsewhere.
    [Fact]
    public void AStoreEnteredByABranchHasNoProducer()
    {
        var body = Body([Vector(), Op(CilOperation.Branch, new CilOperand.BranchTarget(3)), Op(CilOperation.StoreLocal, new CilOperand.Index(0))]);

        Assert.Empty(Finder().Find(body, [3]));
    }

    private StoredVectorProducerFinder Finder() => new(_graphs, _stacks);

    private static CilInstruction Vector() => Op(CilOperation.LoadVector128, new CilOperand.VectorBytes(1, 2));

    private sealed class CountingGraphs(IControlFlowGraphBuilder inner) : IControlFlowGraphBuilder
    {
        public int Built { get; private set; }

        public ControlFlowGraph Build(CilMethodBody methodBody)
        {
            Built++;
            return inner.Build(methodBody);
        }
    }

    private sealed class CountingStacks(ITypedStackValidator inner) : ITypedStackValidator
    {
        public int Validated { get; private set; }

        public ValidatedControlFlowGraph Validate(ControlFlowGraph graph)
        {
            Validated++;
            return inner.Validate(graph);
        }
    }
}
