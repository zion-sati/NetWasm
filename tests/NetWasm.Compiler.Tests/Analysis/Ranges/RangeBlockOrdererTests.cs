// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.Analysis.Ranges;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.Tests.Analysis.Ranges;

using static RangeFixture;

public sealed class RangeBlockOrdererTests
{
    private static (CilOperation, CilOperand?) Load => Code(CilOperation.LoadArgument, 0);

    // The blocks' first offsets, in the order they run.
    private static int[] Order(CilMethodBody body, params int[] roots)
    {
        var graph = Graph(body);
        var walk = new BlockWalker().Walk(graph, roots.Prepend(0).Select(offset => graph.GetBlockAtOffset(offset).Index));
        var order = new RangeBlockOrderer(new LoopHeaderFinder()).Order(walk);
        Assert.Equal(graph.ReachableBlocks.Order(), order.Order());
        return [.. order.Select(block => graph.GetBlock(block).StartOffset)];
    }

    // Whichever way the header branches: to the loop's end, with the body next, or to the body, which stands last.
    [Fact]
    public void ALoopsBodyComesBeforeWhatFollowsTheLoop()
    {
        Assert.Equal([0, 2, 3], Order(Body([IntType], [],
            Load, Jump(CilOperation.BranchIfTrue, 3), Jump(CilOperation.Branch, 0), Code(CilOperation.Return))));
        Assert.Equal([0, 3, 2], Order(Body([IntType], [],
            Load, Jump(CilOperation.BranchIfTrue, 3), Code(CilOperation.Return), Jump(CilOperation.Branch, 0))));
    }

    [Fact]
    public void ALoopInsideAnotherComesBeforeTheRestOfTheOuterOne() =>
        Assert.Equal([0, 2, 5, 4, 6], Order(Body([IntType], [],
            Load, Jump(CilOperation.BranchIfTrue, 6),
            Load, Jump(CilOperation.BranchIfTrue, 5),
            Jump(CilOperation.Branch, 0),
            Jump(CilOperation.Branch, 2),
            Code(CilOperation.Return))));

    // The first loop's copy, at the end, leads back to the second loop.
    [Fact]
    public void ACopyAtTheEndComesBeforeWhatItLeadsTo()
    {
        var order = Order(Body([IntType], [],
            Load, Jump(CilOperation.BranchIfTrue, 7),
            Load, Jump(CilOperation.BranchIfTrue, 2),
            Load, Jump(CilOperation.BranchIfTrue, 4),
            Code(CilOperation.Return),
            Load, Jump(CilOperation.BranchIfTrue, 7),
            Jump(CilOperation.Branch, 4)));

        Assert.Equal(0, order[0]);
        Assert.Equal([2, 7, 9], order[1..4].Order());
        Assert.Equal([4, 6], order[4..]);
    }

    [Fact]
    public void ALoopWithTwoEntriesStartsWhereTheWalkEntersIt() =>
        Assert.Equal([0, 3, 2, 5], Order(Body([IntType], [],
            Load, Jump(CilOperation.BranchIfTrue, 3), Jump(CilOperation.Branch, 3),
            Load, Jump(CilOperation.BranchIfTrue, 2), Code(CilOperation.Return))));

    // No block leads to the loop a handler starts with.
    [Fact]
    public void AHandlersLoopStartsAtTheHandler()
    {
        var order = Order(Body([IntType], [], false, [new(CilExceptionRegionKind.Finally, 0, 2, 2, 4, null, null)],
            Code(CilOperation.Nop), Jump(CilOperation.Leave, 6),
            Load, Jump(CilOperation.BranchIfTrue, 5), Jump(CilOperation.Branch, 2), Code(CilOperation.EndFinally),
            Code(CilOperation.Return)), 2);

        Assert.Equal([2, 4, 5], order.Where(static offset => offset is >= 2 and < 6));
    }

    [Fact]
    public void EveryArgumentIsRequired()
    {
        Assert.Throws<ArgumentNullException>(() => new RangeBlockOrderer(null!));
        Assert.Throws<ArgumentNullException>(() => new RangeBlockOrderer(new LoopHeaderFinder()).Order(null!));
    }
}
