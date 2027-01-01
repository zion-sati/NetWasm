// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring.DispatcherLabels;

// An exit that ends a finally, fault or filter handler must stay last in the handler, where labels need not put it. A
// protected block's code goes back into the dispatcher by the dispatcher's own means, and is no part of what goes back in
// another way. What a dispatcher nested in the exit does is between it and its own exits, except that one of those may be
// a block of the dispatcher's: falling out of it goes back there, by the block the nested dispatcher selected last.
internal sealed class DispatcherExitClassifier : IDispatcherExitClassifier
{
    public DispatcherExitKind Classify(StructuredSequenceDraft exit, IReadOnlySet<int> blocks)
    {
        ArgumentNullException.ThrowIfNull(blocks);
        var search = new Search(blocks);
        search.Visit(exit);
        return search.EndsAHandler || search.ProtectedGoesBack || search.NestedGoesBack || (search.GoesBack && search.HoldsOwnRegion)
            ? DispatcherExitKind.NeedsDispatcher
            : search.GoesBack ? DispatcherExitKind.GoesBack : DispatcherExitKind.Leaves;
    }

    private sealed class Search(IReadOnlySet<int> blocks) : StructuredSequenceDraftVisitor
    {
        private int _nested;

        public bool GoesBack { get; private set; }

        public bool ProtectedGoesBack { get; private set; }

        public bool NestedGoesBack { get; private set; }

        public bool EndsAHandler { get; private set; }

        public bool HoldsOwnRegion { get; private set; }

        protected override bool Descends(StructuredRegionDraft region) =>
            region is StructuredSequenceDraft || StructuredDraftBodies.HasBodies(region);

        protected override void Enter(StructuredRegionDraft region)
        {
            if (region is StructuredDispatcherDraft dispatcher)
            {
                _nested++;
                HoldsOwnRegion = true;
                NestedGoesBack |= dispatcher.Exits.Any(exit => blocks.Contains(exit.TargetBlock));
            }
        }

        protected override void Leave(StructuredRegionDraft region)
        {
            if (region is StructuredDispatcherDraft)
            {
                _nested--;
            }
        }

        protected override void VisitLeaf(StructuredRegionDraft region)
        {
            if (_nested != 0)
            {
                return;
            }
            switch (region)
            {
                case StructuredDispatcherContinueDraft:
                    GoesBack = true;
                    break;
                case StructuredExceptionRegionDraft exception:
                    HoldsOwnRegion = true;
                    ProtectedGoesBack |= !exception.DispatcherContinuations.IsEmpty;
                    break;
                case StructuredBlockDraft { Block.Terminator.Operation: CilOperation.EndFinally or CilOperation.EndFilter }:
                    EndsAHandler = true;
                    break;
            }
        }
    }
}
