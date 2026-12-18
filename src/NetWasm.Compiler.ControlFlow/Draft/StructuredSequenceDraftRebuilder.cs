// Copyright (c) 2026 Zion Sati and NetWasm contributors (https://github.com/zion-sati/NetWasm).
// SPDX-License-Identifier: LicenseRef-NetWasm-Community-1.0

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using NetWasm.Compiler.ControlFlow.Structured;

namespace NetWasm.Compiler.ControlFlow.Draft;

// Template method: rebuilds a draft sequence and every sequence nested in it, without recursion. Structured code nests
// as deep as its labeled blocks and dispatchers (a switch through a table nests a labeled block per target), and the
// browser compiler runs on the engine's stack, so the nesting lives in a heap stack of frames here. The hooks run in
// the order a recursive rebuild would run them: a region's own work, then each of its bodies in reading order, each
// after EnterBody, then the region's rebuild from its rebuilt bodies. TState carries what a
// region's own work finds to its rebuild. A pass whose leaves hold code of their own (an exception region's group)
// rebuilds that code as heap calls before the leaf (BeforeLeaf), so it nests on the same heap stack.
internal abstract class StructuredSequenceDraftRebuilder<TRegion, TSequence, TState>
    where TRegion : class
{
    public TSequence Rebuild(StructuredSequenceDraft sequence)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        return (TSequence)new HeapRecursion<object?>().Run(Rebuilding(sequence))!;
    }

    // The rebuild as a heap-recursive call that returns the TSequence.
    public IEnumerable<HeapCall<object?>> RebuildCalls(StructuredSequenceDraft sequence)
    {
        ArgumentNullException.ThrowIfNull(sequence);
        return Rebuilding(sequence);
    }

    private IEnumerable<HeapCall<object?>> Rebuilding(StructuredSequenceDraft sequence)
    {
        var frames = new Stack<Frame>();
        frames.Push(Frame.Of(sequence));
        while (true)
        {
            var frame = frames.Peek();
            if (frame.Container is not { } container)
            {
                if (frame.Next < frame.Sequence!.Regions.Length)
                {
                    var region = frame.Sequence.Regions[frame.Next++];
                    if (Descends(region))
                    {
                        frames.Push(new Frame
                        {
                            Container = region,
                            Bodies = new TSequence[StructuredDraftBodies.Count(region)],
                            State = Begin(region),
                        });
                    }
                    else
                    {
                        if (BeforeLeaf(region) is { } call)
                        {
                            yield return HeapCall.Call(call);
                        }
                        if (RebuildLeaf(region) is { } rebuilt)
                        {
                            frame.Regions!.Add(rebuilt);
                        }
                    }
                    continue;
                }
                frames.Pop();
                var done = CreateSequence(frame.Regions!.DrainToImmutable(), frame.Sequence);
                if (frames.Count == 0)
                {
                    yield return HeapCall.Return<object?>(done);
                    yield break;
                }
                var owner = frames.Peek();
                owner.Bodies![owner.Body++] = done;
                continue;
            }
            if (frame.Body < frame.Bodies!.Length)
            {
                frame.State = EnterBody(container, frame.Body, frame.State);
                frames.Push(Frame.Of(StructuredDraftBodies.Body(container, frame.Body)));
                continue;
            }
            frames.Pop();
            frames.Peek().Regions!.Add(RebuildRegion(container, frame.Bodies, frame.State));
        }
    }

    // Whether the rebuild descends into the region's bodies; otherwise it is a leaf.
    protected virtual bool Descends(StructuredRegionDraft region) => StructuredDraftBodies.HasBodies(region);

    // A heap-recursive call to run before the leaf's rebuild, or null for none.
    protected virtual IEnumerable<HeapCall<object?>>? BeforeLeaf(StructuredRegionDraft region) => null;

    // The rebuilt leaf, or null to leave it out of its sequence.
    protected abstract TRegion? RebuildLeaf(StructuredRegionDraft region);

    // A region's own work before its first body; what it returns reaches EnterBody and RebuildRegion.
    protected virtual TState Begin(StructuredRegionDraft region) => default!;

    // A region's work before its body at index.
    protected virtual TState EnterBody(StructuredRegionDraft region, int index, TState state) => state;

    protected abstract TRegion RebuildRegion(StructuredRegionDraft region, TSequence[] bodies, TState state);

    protected abstract TSequence CreateSequence(ImmutableArray<TRegion> regions, StructuredSequenceDraft original);

    private sealed class Frame
    {
        // A sequence's frame: the sequence, the next region to rebuild and the rebuilt ones.
        public StructuredSequenceDraft? Sequence;
        public int Next;
        public ImmutableArray<TRegion>.Builder? Regions;

        // A region's frame: the region, its rebuilt bodies, the next body and the region's state.
        public StructuredRegionDraft? Container;
        public TSequence[]? Bodies;
        public int Body;
        public TState State = default!;

        public static Frame Of(StructuredSequenceDraft sequence) => new()
        {
            Sequence = sequence,
            Regions = ImmutableArray.CreateBuilder<TRegion>(sequence.Regions.Length),
        };
    }
}
