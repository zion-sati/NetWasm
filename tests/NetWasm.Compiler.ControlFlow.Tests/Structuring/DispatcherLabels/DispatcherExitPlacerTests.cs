// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.DispatcherLabels;

using static ControlFlowTestSupport;

public sealed class DispatcherExitPlacerTests
{
    // block 3 { if (0) { br 3 } else { 6 } } 6
    [Fact]
    public void AnExitsCodeStandsWhereItsBlockDoesAndLeavesForTheEnd()
    {
        var range = new StructuredSequenceDraft([
            new StructuredLabeledBlockDraft(3, new([
                new StructuredIfDraft(LoopWithExits.Block(0).Block, new([new StructuredLabelBranchDraft(3)]), new([LoopWithExits.Block(6)])),
            ])),
            LoopWithExits.Block(5),
        ]);
        var exit = new StructuredSequenceDraft([LoopWithExits.Block(6), LoopWithExits.Block(2)]);

        var placed = new DispatcherExitPlacer().Place(range,
            [new(LoopWithExits.At(6), exit), new(LoopWithExits.At(5), StructuredSequenceDraft.Empty)], end: 40);

        var labeled = Assert.IsType<StructuredLabeledBlockDraft>(placed.Regions[0]);
        var conditional = Assert.IsType<StructuredIfDraft>(Assert.Single(labeled.Body.Regions));
        Assert.Equal([new StructuredLabelBranchDraft(3)], conditional.WhenTrue.Regions);
        Assert.Equal([.. exit.Regions, new StructuredLabelBranchDraft(40)], conditional.WhenFalse.Regions);
        Assert.Equal([new StructuredLabelBranchDraft(40)], placed.Regions.Skip(1));
    }

    [Fact]
    public void RejectsAMissingRange() =>
        Assert.Throws<ArgumentNullException>(() => new DispatcherExitPlacer().Place(null!, [], 1));
}
