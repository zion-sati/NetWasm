// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow;
using NetWasm.Compiler.Core;
using NetWasm.Compiler.Analysis.Loops.InvariantSlots;
using Xunit;
using static NetWasm.Compiler.Tests.LoopInvariantSlotPlannerTests;
using Slot = (bool IsArgument, int Index);

namespace NetWasm.Compiler.Tests.Analysis.Loops.InvariantSlots;

public sealed class StoreBlockIndexerTests
{
    [Fact]
    public void RequiresTheDominanceAnalyzer() => Assert.Throws<ArgumentNullException>(() => new StoreBlockIndexer(null!));

    [Fact]
    public void GivesEachSlotTheSortedPositionsOfItsStoreBlocks()
    {
        var flow = Flow([(CilOperation.Branch, new CilOperand.BranchTarget(1)), Ret()]);
        var indexer = new StoreBlockIndexer(new ControlFlowDominanceAnalyzer(new DominatorTreeBuilder()));

        var index = indexer.Index(flow.Graph, new Dictionary<Slot, List<int>> { [(false, 2)] = [1, 0, 1] }, [0, 1]);

        Assert.Equal(new[] { index.Walk.Position(0), index.Walk.Position(1) }.Order(), index.Blocks[(false, 2)]);
    }
}
