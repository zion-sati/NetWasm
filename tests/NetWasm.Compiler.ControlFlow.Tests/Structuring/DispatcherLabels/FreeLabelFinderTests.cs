// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.ControlFlow.Structuring;
using NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Tests.Structuring.DispatcherLabels;

using static ControlFlowTestSupport;

public sealed class FreeLabelFinderTests
{
    [Fact]
    public void TheLabelIsPastTheBlocksAndTheCopies()
    {
        var graph = LoopWithExits.Graph.Graph;
        var count = graph.Blocks.Length;
        var finder = new FreeLabelFinder();

        Assert.Equal(count, finder.Find(graph, new([LoopWithExits.Block(0), new StructuredLabeledBlockDraft(1, StructuredSequenceDraft.Empty)])));
        Assert.Equal(count + 3, finder.Find(graph, new([
            new StructuredLabeledBlockDraft(count + 2, new([new StructuredLabeledLoopDraft(count + 1, StructuredSequenceDraft.Empty)])),
        ])));
        Assert.Equal(count + 6, finder.Find(graph, new([
            new StructuredLabeledBlockDraft(count + 2, new([new StructuredLabeledLoopDraft(count + 5, StructuredSequenceDraft.Empty)])),
            new StructuredIfDraft(LoopWithExits.Block(0).Block, StructuredSequenceDraft.Empty, StructuredSequenceDraft.Empty),
        ])));
    }

    [Fact]
    public void RejectsAMissingGraph() =>
        Assert.Throws<ArgumentNullException>(() => new FreeLabelFinder().Find(null!, StructuredSequenceDraft.Empty));
}
