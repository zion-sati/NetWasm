// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;

internal sealed class DispatcherExitPlacer : IDispatcherExitPlacer
{
    public StructuredSequenceDraft Place(
        StructuredSequenceDraft range,
        ImmutableArray<StructuredDispatcherExitDraft> exits,
        int end)
    {
        ArgumentNullException.ThrowIfNull(range);
        return new Placement(exits.ToDictionary(static exit => exit.TargetBlock, static exit => exit.Body), end).Rebuild(range);
    }

    private sealed class Placement(Dictionary<int, StructuredSequenceDraft> exits, int end) :
        StructuredSequenceDraftRebuilder<StructuredRegionDraft, StructuredSequenceDraft, ValueTuple>
    {
        protected override StructuredRegionDraft RebuildLeaf(StructuredRegionDraft region) => region;

        protected override StructuredRegionDraft RebuildRegion(
            StructuredRegionDraft region,
            StructuredSequenceDraft[] bodies,
            ValueTuple state) => StructuredDraftBodies.With(region, bodies);

        protected override StructuredSequenceDraft CreateSequence(
            ImmutableArray<StructuredRegionDraft> regions,
            StructuredSequenceDraft original) => new([.. regions.SelectMany(Code)]);

        private IEnumerable<StructuredRegionDraft> Code(StructuredRegionDraft region) =>
            region is StructuredBlockDraft block && exits.TryGetValue(block.Block.Index, out var body)
                ? body.Regions.Add(new StructuredLabelBranchDraft(end))
                : [region];
    }
}
