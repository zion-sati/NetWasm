// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

public sealed class LoopExitExtensionCollectorTests
{
    // 0: if (arg) goto 4; 2: goto 6; 4: nop; goto 6; 6: if (arg) goto 0; 8: return
    private static readonly ControlFlowGraph Graph = ControlFlowGraphBuilder.Build(Body(CliValueKind.Void, 1, [],
        I(0, CilOperation.LoadArgument, new CilOperand.Index(0)),
        I(1, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(4)),
        I(2, CilOperation.Nop),
        I(3, CilOperation.Branch, new CilOperand.BranchTarget(6)),
        I(4, CilOperation.Nop),
        I(5, CilOperation.Branch, new CilOperand.BranchTarget(6)),
        I(6, CilOperation.LoadArgument, new CilOperand.Index(0)),
        I(7, CilOperation.BranchIfTrue, new CilOperand.BranchTarget(0)),
        I(8, CilOperation.Return)));

    [Fact]
    public void TheCodeAnExitReachesBeforeTheLoopOrItsPrimaryExitIsCollected() =>
        Assert.Equal([4, 6], Collect(component: [0], primaryExit: 8, exits: [4]));

    [Fact]
    public void CodeSeveralExitsReachIsCollectedOnce() =>
        Assert.Equal([2, 4, 6], Collect(component: [0], primaryExit: 8, exits: [2, 4]));

    [Fact]
    public void AnExitThatIsThePrimaryOneOrInTheLoopAddsNothing()
    {
        Assert.Empty(Collect(component: [0, 2], primaryExit: 4, exits: [2, 4]));
        Assert.Empty(Collect(component: [0], primaryExit: 4, exits: []));
    }

    // Blocks by the offset they start at.
    private static int[] Collect(int[] component, int primaryExit, int[] exits)
    {
        var extension = new LoopExitExtensionCollector().Collect(Graph, Blocks(component), Block(primaryExit), Blocks(exits));
        return [.. extension.Select(block => Graph.GetBlock(block).StartOffset).Order()];
    }

    private static ImmutableHashSet<int> Blocks(int[] offsets) => [.. offsets.Select(Block)];

    private static int Block(int offset) => Graph.GetBlockAtOffset(offset).Index;
}
