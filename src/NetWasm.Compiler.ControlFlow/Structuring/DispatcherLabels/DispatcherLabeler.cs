// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;

// A dispatcher runs a jump table before each of its blocks, so a loop laid out as one runs it for every step. The
// dispatchers nested in a dispatcher's exits are laid out before it: only one that stays can still be gone back to.
internal sealed class DispatcherLabeler(ILabeledDispatcherBuilder dispatchers) : IDispatcherLabeler
{
    private readonly ILabeledDispatcherBuilder _dispatchers = dispatchers ?? throw new ArgumentNullException(nameof(dispatchers));

    public StructuredSequenceDraft Label(ValidatedControlFlowGraph validated, StructuredSequenceDraft sequence)
    {
        ArgumentNullException.ThrowIfNull(validated);
        ArgumentNullException.ThrowIfNull(sequence);
        return StructuredDispatcherDrafts.Contains(sequence) ? new Labels(validated, _dispatchers).Rebuild(sequence) : sequence;
    }

    private sealed class Labels(ValidatedControlFlowGraph validated, ILabeledDispatcherBuilder dispatchers) :
        StructuredSequenceDraftRebuilder<StructuredRegionDraft, StructuredSequenceDraft, ValueTuple>
    {
        protected override StructuredRegionDraft RebuildLeaf(StructuredRegionDraft region) => region;

        protected override StructuredRegionDraft RebuildRegion(
            StructuredRegionDraft region,
            StructuredSequenceDraft[] bodies,
            ValueTuple state)
        {
            var rebuilt = StructuredDraftBodies.With(region, bodies);
            return rebuilt is StructuredDispatcherDraft dispatcher && dispatchers.Build(validated, dispatcher) is { } labeled
                ? labeled
                : rebuilt;
        }

        protected override StructuredSequenceDraft CreateSequence(
            ImmutableArray<StructuredRegionDraft> regions,
            StructuredSequenceDraft original) => new(regions);
    }
}
