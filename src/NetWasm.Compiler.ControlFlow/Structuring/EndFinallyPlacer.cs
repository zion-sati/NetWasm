// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.Linq;
using NetWasm.Compiler.ControlFlow.Draft;
using NetWasm.Compiler.Core;

namespace NetWasm.Compiler.ControlFlow.Structuring;

// Emission writes no branch for endfinally in the handler's own code: a finally or fault handler is left by falling out
// of its end, so its endfinally must end it (StructuredHandlerEndValidator, which names the places that do branch).
// Structuring a handler can place code after the block that ends with endfinally: a block that never returns and that
// several branches share becomes their join, which follows the labeled block around them, the endfinally included (a
// finally whose inlined Span<T>.CopyTo calls share their throw helper's call). Such a handler keeps its structure with
// its endfinally block moved to its end: the body becomes a labeled block whose next block is the endfinally block,
// each place that reached that block branches out of it, and the block's code follows. A handler whose endfinally
// already ends it is returned as it is.
internal sealed class EndFinallyPlacer : IEndFinallyPlacer
{
    public StructuredSequenceDraft Place(StructuredSequenceDraft handler)
    {
        if (!HasMisplacedEndFinally(handler, ends: true))
        {
            return handler;
        }
        var endFinallyBlocks = new Dictionary<int, StructuredBlockDraft>();
        Collect(handler, endFinallyBlocks);
        // Only one block's code can come last; a handler with two endfinally blocks keeps its structure, which the
        // validator rejects with its own message.
        if (endFinallyBlocks.Count != 1)
        {
            return handler;
        }
        var (block, occurrence) = endFinallyBlocks.Single();
        return new([
            new StructuredLabeledBlockDraft(block, Redirect(handler, block)),
            occurrence with { IsOriginal = true },
        ]);
    }

    private static bool EndsWithEndFinally(StructuredBlockDraft block) =>
        block.Block.Terminator.Operation == CilOperation.EndFinally;

    // The validator's rule on a draft: an endfinally stands where falling out of it reaches the handler's end. The
    // nested sequences wait in a heap stack, each with whether falling out of it ends the handler.
    private static bool HasMisplacedEndFinally(StructuredSequenceDraft handler, bool ends)
    {
        var pending = new Stack<(StructuredSequenceDraft Sequence, bool Ends)>();
        pending.Push((handler, ends));
        while (pending.TryPop(out var current))
        {
            var (sequence, sequenceEnds) = current;
            for (var index = 0; index < sequence.Regions.Length; index++)
            {
                var last = sequenceEnds && index == sequence.Regions.Length - 1;
                switch (sequence.Regions[index])
                {
                    case StructuredBlockDraft block when !last && EndsWithEndFinally(block):
                        return true;
                    case StructuredSequenceDraft nested:
                        pending.Push((nested, last));
                        break;
                    case StructuredIfDraft conditional:
                        pending.Push((conditional.WhenTrue, last));
                        pending.Push((conditional.WhenFalse, last));
                        break;
                    case StructuredLoopDraft loop:
                        pending.Push((loop.Body, false));
                        pending.Push((loop.ContinueBody, false));
                        pending.Push((loop.ExitBody, last));
                        break;
                    case StructuredPostTestLoopDraft loop:
                        pending.Push((loop.Body, false));
                        pending.Push((loop.ContinueBody, false));
                        pending.Push((loop.ExitBody, last));
                        break;
                    case StructuredLabeledBlockDraft labeled:
                        pending.Push((labeled.Body, false));
                        break;
                    case StructuredLabeledLoopDraft loop:
                        pending.Push((loop.Body, last));
                        break;
                }
            }
        }

        return false;
    }

    // Every occurrence of a block that ends with endfinally, outside dispatchers (which branch out on their own) and
    // nested exception regions (whose handlers are their own).
    private static void Collect(StructuredSequenceDraft sequence, Dictionary<int, StructuredBlockDraft> blocks) =>
        new EndFinallySearch(blocks).Visit(sequence);

    // The sequence with each occurrence of the endfinally block replaced by a branch to the labeled block that ends
    // where its code follows.
    private static StructuredSequenceDraft Redirect(StructuredSequenceDraft sequence, int block) =>
        new Redirection(block).Rebuild(sequence);

    // The handler's own code: its nested sequences and bodies, but not a dispatcher's exits.
    private static bool HoldsHandlerCode(StructuredRegionDraft region) =>
        region is StructuredSequenceDraft ||
        (region is not StructuredDispatcherDraft && StructuredDraftBodies.HasBodies(region));

    private sealed class EndFinallySearch(Dictionary<int, StructuredBlockDraft> blocks) : StructuredSequenceDraftVisitor
    {
        protected override bool Descends(StructuredRegionDraft region) => HoldsHandlerCode(region);

        protected override void VisitLeaf(StructuredRegionDraft region)
        {
            if (region is StructuredBlockDraft block && EndsWithEndFinally(block))
            {
                blocks.TryAdd(block.Block.Index, block);
            }
        }
    }

    private sealed class Redirection(int block) :
        StructuredSequenceDraftRebuilder<StructuredRegionDraft, StructuredSequenceDraft, ValueTuple>
    {
        protected override bool Descends(StructuredRegionDraft region) => HoldsHandlerCode(region);

        protected override StructuredRegionDraft RebuildLeaf(StructuredRegionDraft region) =>
            region is StructuredBlockDraft code && code.Block.Index == block
                ? new StructuredLabelBranchDraft(block)
                : region;

        protected override StructuredRegionDraft RebuildRegion(
            StructuredRegionDraft region,
            StructuredSequenceDraft[] bodies,
            ValueTuple state) => StructuredDraftBodies.With(region, bodies);

        protected override StructuredSequenceDraft CreateSequence(
            ImmutableArray<StructuredRegionDraft> regions,
            StructuredSequenceDraft original) => new(regions);
    }
}
