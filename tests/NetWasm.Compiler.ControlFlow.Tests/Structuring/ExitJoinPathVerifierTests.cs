// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring;

using static ControlFlowTestSupport;

// Whether every path from an exit reaches the join, or ends the region before it, without re-entering the loop.
public sealed class ExitJoinPathVerifierTests
{
    private readonly ExitJoinPathVerifier _verifier = new();

    [Fact]
    public void AnExitThatIsTheJoinArrivesAtOnce()
    {
        var (graph, exits, loop, allowed) = ExitJoinGraphs.Protected();

        Assert.True(_verifier.Verify(graph, exits[1], exits[1], loop, allowed));
    }

    // Exit 5 goes on to 7 or leaves the protected block, which ends the region.
    [Fact]
    public void APathThatLeavesTheAllowedBlocksByALeaveEndsTheRegion()
    {
        var (graph, exits, loop, allowed) = ExitJoinGraphs.Protected();

        Assert.True(_verifier.Verify(graph, exits[0], exits[1], loop, allowed));
    }

    [Fact]
    public void APathBackIntoTheLoopFails()
    {
        var (graph, exits, loop, allowed) = ExitJoinGraphs.Protected(CilOperation.Branch);

        Assert.False(_verifier.Verify(graph, exits[0], exits[1], loop, allowed));
    }

    [Theory]
    [InlineData(CilOperation.Return)]
    [InlineData(CilOperation.Throw)]
    public void AReturnAndAThrowEndTheRegion(CilOperation end)
    {
        var graph = ExitJoinGraphs.Unprotected(end);
        int Block(int offset) => graph.GetBlockAtOffset(offset).Index;

        Assert.True(_verifier.Verify(graph, Block(5), Block(7), [Block(1), Block(3)], graph.ReachableBlocks));
    }

    // Exit 6 goes on to 8, or ends the catch handler at 10 with a rethrow.
    [Fact]
    public void ARethrowEndsTheRegion()
    {
        var (graph, exits, loop, handler) = ExitJoinGraphs.CatchHandler();

        Assert.True(_verifier.Verify(graph, exits[0], exits[1], loop, handler));
    }

    // An endfinally is neither a return nor a throw: that path neither arrives nor ends the region.
    [Fact]
    public void APathThatEndsAHandlerFails()
    {
        var (graph, exits, loop, handler) = ExitJoinGraphs.Handler();

        Assert.False(_verifier.Verify(graph, exits[0], exits[1], loop, handler));
    }

    // Only a leave may go out of the allowed blocks.
    [Fact]
    public void ABranchOutOfTheAllowedBlocksOtherThanALeaveFails()
    {
        var graph = ExitJoinGraphs.Unprotected(CilOperation.Return);
        int Block(int offset) => graph.GetBlockAtOffset(offset).Index;

        Assert.False(_verifier.Verify(graph, Block(5), Block(7), [Block(1), Block(3)], graph.ReachableBlocks.Remove(Block(9))));
    }
}
