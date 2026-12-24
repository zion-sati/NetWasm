// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.Analysis.Loops;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests;

public sealed class LoopMethodBuilderTests
{
    // for (i = 0; i < 10; i++); return i: the entry, the step, the test and the return are four blocks.
    private static CilMethodBody Body() =>
        LoopFixture.Body(new CilBuilder().Loop(0, static code => code).Local(CilOperation.LoadLocal, 0).Return());

    // Each block starts at its first instruction's index in the body, and the producer table reads the stacks given: the
    // step's store stores the addition before it.
    [Fact]
    public void EachBlockStartsAtItsFirstInstructionAndTheProducersReadTheGivenStacks()
    {
        var body = Body();
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var dominators = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()).Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);

        var method = new LoopMethodBuilder().Build(graph, dominators, LoopFixture.Stacks(LoopFixture.Method(body)));

        Assert.Same(body, method.Body);
        Assert.Same(graph, method.Graph);
        Assert.Same(dominators, method.Dominators);
        Assert.Equal([0, 3, 7, 10], method.BlockStarts.Order());
        Assert.All(graph.Blocks, block => Assert.Same(block.Instructions[0], body.Instructions[method.BlockStarts[block.Index]]));
        Assert.Equal(CilOperation.StoreLocal, body.Instructions[6].Operation);
        Assert.Equal(5, method.Producers.Top(6));
    }

    [Fact]
    public void NullArgumentsThrow()
    {
        var method = LoopFixture.Method(Body());
        var stacks = LoopFixture.Stacks(method);
        var builder = new LoopMethodBuilder();

        Assert.Throws<ArgumentNullException>(() => builder.Build(null!, method.Dominators, stacks));
        Assert.Throws<ArgumentNullException>(() => builder.Build(method.Graph, null!, stacks));
        Assert.Throws<ArgumentNullException>(() => builder.Build(method.Graph, method.Dominators, null!));
    }
}
