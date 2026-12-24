// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using static NetWasm.Compiler.Tests.Analysis.Ranges.RangeFixture;

namespace NetWasm.Compiler.Tests.Analysis.Ranges;

public sealed class BlockWalkerTests
{
    [Fact]
    public void FindsTheEdgesThatReturnToABlockStillBeingWalked()
    {
        var graph = Graph(Body([IntType], [],
            Code(CilOperation.LoadArgument, 0), Jump(CilOperation.BranchIfTrue, 4),
            Jump(CilOperation.Branch, 5), Code(CilOperation.Nop),
            Jump(CilOperation.Branch, 5),
            Code(CilOperation.LoadArgument, 0), Jump(CilOperation.BranchIfTrue, 0),
            Code(CilOperation.Return)));
        var loopEnd = graph.Blocks.Single(block => block.StartOffset == 5).Index;

        // The two paths meet at the loop's end, which the second walk into it finds finished; a second root already
        // walked is not walked again.
        var walk = new BlockWalker().Walk(graph, [0, loopEnd]);

        Assert.Equal([(loopEnd, 0)], walk.BackEdges);
        Assert.Equal(graph.ReachableBlocks.Order(), walk.Entered.Order());
        Assert.Equal(graph.ReachableBlocks.Order(), walk.Left.Order());
    }

    [Fact]
    public void ABlockThatBranchesToItselfIsItsOwnLoop()
    {
        var graph = Graph(Body([IntType], [],
            Code(CilOperation.LoadArgument, 0), Jump(CilOperation.BranchIfTrue, 0), Code(CilOperation.Return)));

        Assert.Equal([(0, 0)], new BlockWalker().Walk(graph, [0]).BackEdges);
    }

    // Of the two ways to the end, the second meets it already left; the entry is the last block both share.
    [Fact]
    public void GivesEachOtherEdgeWithTheLastBlockThePathsToItsEndsShare()
    {
        var walk = new BlockWalker().Walk(Graph(Body([IntType], [],
            Code(CilOperation.LoadArgument, 0), Jump(CilOperation.BranchIfTrue, 3),
            Jump(CilOperation.Branch, 4), Code(CilOperation.Nop), Code(CilOperation.Return))), [0]);

        Assert.Equal(4, walk.OtherEdges.Count);
        Assert.Equal(0, walk.Entered[0]);
        Assert.Equal(0, walk.Left[^1]);
        Assert.Empty(walk.BackEdges);
        var end = walk.Left[0];
        Assert.Equal([walk.Entered[1], 0], walk.OtherEdges.Where(edge => edge.To == end).Select(edge => edge.Shared));
    }

    // An edge to a block only an earlier root leads to can be in no loop.
    [Fact]
    public void AnEdgeBetweenTwoRootsBlocksIsLeftOut()
    {
        var graph = Graph(Body([], [], false, [new(CilExceptionRegionKind.Catch, 0, 2, 2, 2, new EntityKey(new AssemblyIdentity("caught"), 0x01000001), null)],
            Code(CilOperation.Nop), Jump(CilOperation.Leave, 4),
            Code(CilOperation.Pop), Jump(CilOperation.Leave, 4), Code(CilOperation.Return)));
        var handler = graph.GetBlockAtOffset(2).Index;

        var walk = new BlockWalker().Walk(graph, [0, handler]);

        Assert.Contains(handler, walk.Entered);
        Assert.DoesNotContain(walk.OtherEdges, edge => edge.From == handler);
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new BlockWalker().Walk(null!, []));
        Assert.Throws<ArgumentNullException>(() => new BlockWalker().Walk(Graph(Body([], [], Code(CilOperation.Return))), null!));
    }
}
