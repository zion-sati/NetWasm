// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;

internal sealed class SequenceBlockFinder : ISequenceBlockFinder
{
    public IReadOnlySet<int> Find(StructuredSequenceDraft sequence)
    {
        var search = new Search();
        search.Visit(sequence);
        return search.Blocks;
    }

    private sealed class Search : StructuredSequenceDraftVisitor
    {
        public HashSet<int> Blocks { get; } = [];

        protected override bool Descends(StructuredRegionDraft region) =>
            region is StructuredSequenceDraft || StructuredDraftBodies.HasBodies(region);

        protected override void VisitLeaf(StructuredRegionDraft region)
        {
            switch (region)
            {
                case StructuredBlockDraft block:
                    Blocks.Add(block.Block.Index);
                    break;
                case StructuredSwitchDraft table:
                    Blocks.Add(table.Head.Index);
                    Blocks.UnionWith(table.Chain.Select(static block => block.Index));
                    break;
            }
        }

        protected override void Enter(StructuredRegionDraft region)
        {
            switch (region)
            {
                case StructuredIfDraft conditional:
                    Blocks.Add(conditional.ConditionBlock.Index);
                    break;
                case StructuredLoopDraft { ConditionBlock: { } condition }:
                    Blocks.Add(condition.Index);
                    break;
                case StructuredPostTestLoopDraft loop:
                    Blocks.Add(loop.ConditionBlock.Index);
                    break;
                case StructuredDispatcherDraft dispatcher:
                    Blocks.UnionWith(dispatcher.Blocks.Select(static block => block.Block.Index));
                    break;
            }
        }
    }
}
