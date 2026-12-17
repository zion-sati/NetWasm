// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Draft;

// The walk over draft structured code (see StructuredTreeWalker), for passes that need no context: a region's bodies
// are those StructuredDraftBodies names, and a sequence used as a region is a leaf unless a pass descends into it.
internal abstract class StructuredSequenceDraftVisitor :
    StructuredTreeWalker<StructuredRegionDraft, StructuredSequenceDraft, ValueTuple>
{
    public void Visit(StructuredSequenceDraft sequence) => Walk(sequence, default);

    protected void Schedule(StructuredSequenceDraft sequence) => Schedule(sequence, default);

    protected sealed override ImmutableArray<StructuredRegionDraft> RegionsOf(StructuredSequenceDraft sequence) =>
        sequence.Regions;

    protected sealed override int BodyCountOf(StructuredRegionDraft region) => StructuredDraftBodies.Count(region);

    protected sealed override StructuredSequenceDraft BodyOf(StructuredRegionDraft region, int index) =>
        StructuredDraftBodies.Body(region, index);

    protected override bool Descends(StructuredRegionDraft region) => StructuredDraftBodies.HasBodies(region);

    protected sealed override void VisitLeaf(StructuredRegionDraft region, ValueTuple context) => VisitLeaf(region);

    protected sealed override void Enter(StructuredRegionDraft region, ValueTuple context) => Enter(region);

    protected sealed override ValueTuple EnterBody(StructuredRegionDraft region, int index, ValueTuple context)
    {
        EnterBody(region, index);
        return context;
    }

    protected sealed override void Leave(StructuredRegionDraft region, ValueTuple context) => Leave(region);

    protected abstract void VisitLeaf(StructuredRegionDraft region);

    protected virtual void Enter(StructuredRegionDraft region)
    {
    }

    // Runs before the region's body at index.
    protected virtual void EnterBody(StructuredRegionDraft region, int index)
    {
    }

    protected virtual void Leave(StructuredRegionDraft region)
    {
    }
}
