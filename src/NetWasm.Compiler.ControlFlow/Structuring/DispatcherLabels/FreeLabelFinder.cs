// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;

// The blocks' numbers are labels too, and a copy of a block is numbered past them.
internal sealed class FreeLabelFinder : IFreeLabelFinder
{
    public int Find(ControlFlowGraph graph, StructuredSequenceDraft sequence)
    {
        ArgumentNullException.ThrowIfNull(graph);
        var search = new Search { Next = graph.Blocks.Length };
        search.Visit(sequence);
        return search.Next;
    }

    private sealed class Search : StructuredSequenceDraftVisitor
    {
        public int Next { get; set; }

        protected override void VisitLeaf(StructuredRegionDraft region)
        {
        }

        protected override void Enter(StructuredRegionDraft region)
        {
            switch (region)
            {
                case StructuredLabeledBlockDraft block:
                    Next = Math.Max(Next, block.NextBlock + 1);
                    break;
                case StructuredLabeledLoopDraft loop:
                    Next = Math.Max(Next, loop.HeaderBlock + 1);
                    break;
            }
        }
    }
}
