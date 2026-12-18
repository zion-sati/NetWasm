// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using NetWasm.Compiler.ControlFlow.Draft;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Whether a structured sequence routes through a dispatcher anywhere in its nested code, searched without recursion.
// An exception region is not searched: the reducible structurer takes no method or range that holds one.
internal static class StructuredDispatcherDrafts
{
    public static bool Contains(StructuredSequenceDraft sequence)
    {
        var search = new Search();
        search.Visit(sequence);
        return search.Found;
    }

    private sealed class Search : StructuredSequenceDraftVisitor
    {
        public bool Found { get; private set; }

        // A dispatcher ends the search where it is; a sequence used as a region is searched like a body.
        protected override bool Descends(StructuredRegionDraft region) =>
            region is StructuredSequenceDraft ||
            (region is not StructuredDispatcherDraft && StructuredDraftBodies.HasBodies(region));

        protected override void VisitLeaf(StructuredRegionDraft region)
        {
            if (region is StructuredDispatcherDraft)
            {
                Found = true;
                Stop();
            }
        }
    }
}
