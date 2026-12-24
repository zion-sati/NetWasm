// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Devirtualization.ExactReceivers;
using NetWasm.Compiler.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using static NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers.ReceiverFixtures;
using NetWasm.Compiler.ControlFlow;

namespace NetWasm.Compiler.Tests.Analysis.Devirtualization.ExactReceivers;

public sealed class StoreReachDeciderTests
{
    private static readonly (CilOperation, CilOperand?) Nop = (CilOperation.Nop, null);
    private static readonly (CilOperation, CilOperand?) Return = (CilOperation.Return, null);

    private static bool Reaches(int store, int load, (CilOperation, CilOperand?)[] steps, params CilExceptionRegion[] regions)
    {
        var body = Body(steps, regions: [.. regions]);
        var graph = new ControlFlowGraphBuilderFactory().Create().Build(body);
        var blocks = graph.Blocks.SelectMany(static block => block.Instructions.Select(instruction => (instruction.Offset, block.Index)))
            .ToDictionary(static pair => pair.Offset, static pair => pair.Index);
        var dominators = new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder())
            .Analyze(graph, graph.Entry.Index, graph.ReachableBlocks);
        return new StoreReachDecider().Reaches(body, blocks, dominators, store, load);
    }

    [Fact]
    public void ReachesLaterInItsBlockAndFromADominatingBlock()
    {
        (CilOperation, CilOperand?)[] branching =
            [(CilOperation.LoadInt32, new CilOperand.ConstantI4(1)), (CilOperation.BranchIfTrue, new CilOperand.BranchTarget(3)), Nop, Return];

        Assert.True(Reaches(0, 1, [Nop, Nop, Return]));
        Assert.False(Reaches(1, 0, [Nop, Nop, Return]));
        Assert.True(Reaches(0, 3, branching));
        Assert.False(Reaches(2, 3, branching));
    }

    [Fact]
    public void ReachesNothingBeforeItInAProtectedRegion() =>
        Assert.False(Reaches(3, 2,
            [Nop, Nop, Nop, (CilOperation.Leave, new CilOperand.BranchTarget(6)), Nop, (CilOperation.EndFinally, null), Return],
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 2, 2, 4, 2, null, null)));

    [Theory]
    // Stored before the protected region, which the handler is entered through.
    [InlineData(1, true)]
    // Stored inside the protected region, which may not have run that far.
    [InlineData(2, false)]
    public void ReachesAHandlerThroughItsProtectedRegionsStart(int store, bool expected) =>
        Assert.Equal(expected, Reaches(store, 4,
            [Nop, Nop, Nop, (CilOperation.Leave, new CilOperand.BranchTarget(6)), Nop, (CilOperation.EndFinally, null), Return],
            new CilExceptionRegion(CilExceptionRegionKind.Finally, 2, 2, 4, 2, null, null)));
}
